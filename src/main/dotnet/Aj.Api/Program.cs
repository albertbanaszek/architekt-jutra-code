using System.Text.Json;
using Aj.Api.Categories;
using Aj.Api.Core.Error;
using Aj.Api.Core.Security;
using Aj.Api.Data;
using Aj.Api.Products;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// FastEndpoints (REPR — zamiast klasycznych kontrolerów).
builder.Services.AddFastEndpoints();

// Centralna obsługa wyjątków domenowych (404/409/500) → ErrorResponse.
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// NpgsqlDataSource z EnableDynamicJson() — wymagane, by zapisywać/czytać
// Dictionary<string,object> do kolumn JSONB (manifest, plugin_data, plugin_objects.data).
// Bez tego Npgsql nie potrafi związać Dictionary z parametrem typu jsonb.
// Współdzielony przez EF Core i Dapper (filtry JSONB).
builder.Services.AddNpgsqlDataSource(
    builder.Configuration.GetConnectionString("Default")!,
    b => b.EnableDynamicJson());

// EF Core na współdzielonym data source. Interceptor audytu ustawia
// created_at/updated_at (odpowiednik @CreatedDate/@Version w Javie).
builder.Services.AddSingleton<AuditInterceptor>();
builder.Services.AddDbContext<AjDbContext>((sp, opt) =>
    opt.UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>())
       .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

// Serwisy domenowe (odpowiednik @Service w Javie).
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<DbProductQueryService>();
builder.Services.AddScoped<Aj.Api.Core.Plugin.PluginDescriptorService>();
builder.Services.AddScoped<Aj.Api.Core.Plugin.PluginDataService>();
builder.Services.AddScoped<Aj.Api.Core.Plugin.PluginObjectService>();
builder.Services.AddScoped<Aj.Api.Core.Plugin.DbPluginObjectQueryService>();

// Auth (module-3): konfiguracja JWT + provider tokenów (HS256, sekret Base64).
builder.Services.Configure<Aj.Api.Core.Security.JwtOptions>(
    builder.Configuration.GetSection(Aj.Api.Core.Security.JwtOptions.SectionName));
builder.Services.AddSingleton<Aj.Api.Core.Security.JwtTokenProvider>();
builder.Services.AddScoped<Aj.Api.Users.UserService>();

// JWT bearer (walidacja tokenu) + policy READ/EDIT/PLUGIN_MANAGEMENT (= SecurityConfiguration).
builder.Services.AddAjAuthentication(builder.Configuration);

// OpenTelemetry — traces + metrics (auto-instrumentacja ASP.NET Core, EF Core).
// Eksport OTLP aktywny tylko gdy ustawiono OTEL_EXPORTER_OTLP_ENDPOINT.
builder.Services
    .AddOpenTelemetry()
    .ConfigureResource(r => r.AddService("aj-dotnet"))
    .WithTracing(t =>
    {
        t.AddAspNetCoreInstrumentation()
         .AddEntityFrameworkCoreInstrumentation();
        if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            t.AddOtlpExporter();
    })
    .WithMetrics(m =>
    {
        m.AddAspNetCoreInstrumentation();
        if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
            m.AddOtlpExporter();
    });

var app = builder.Build();

// Wyjątki domenowe → ErrorResponse (przez GlobalExceptionHandler).
app.UseExceptionHandler();

// Front (wspólny dla Javy i .NET) wysyła Content-Type: application/json na KAŻDYM
// żądaniu, też na GET/DELETE bez body. FastEndpoints wtedy próbuje zdeserializować
// puste body jako JSON i zwraca 400 ("input does not contain any JSON tokens").
// Spring/Java to tolerował. Dla parytetu czyścimy Content-Type, gdy żądanie nie ma
// body (GET/DELETE lub Content-Length 0), zanim FastEndpoints zacznie bindować.
app.Use(async (ctx, next) =>
{
    if (!HttpMethods.IsPost(ctx.Request.Method)
        && !HttpMethods.IsPut(ctx.Request.Method)
        && !HttpMethods.IsPatch(ctx.Request.Method)
        && (ctx.Request.ContentLength is null or 0))
    {
        ctx.Request.ContentType = null;
    }
    await next();
});

// Uwierzytelnianie (JWT bearer) + autoryzacja (policy). Przed FastEndpoints, by token
// był rozpoznany i policy egzekwowane na endpointach. Publiczne trasy (login/health/
// assets/SPA) oznaczone AllowAnonymous na endpointach / serwowane statycznie.
app.UseAuthentication();
app.UseAuthorization();

// FastEndpoints — camelCase JSON, by kontrakt zgadzał się z backendem Java.
// (Java/Jackson serializuje camelCase: photoUrl, pluginData, createdAt — to część kontraktu.)
app.UseFastEndpoints(c =>
{
    c.Serializer.Options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    // Daty bez sufiksu Z — jak Java LocalDateTime (część kontraktu).
    c.Serializer.Options.Converters.Add(new Aj.Api.Core.LocalDateTimeJsonConverter());
    // Enumy jako string (np. entityType "PRODUCT") — jak Java EnumType.STRING.
    c.Serializer.Options.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());

    // Błąd walidacji → 400 + ErrorResponse z fieldErrors (kształt zgodny z Javą).
    // FastEndpoints domyślnie ma inny kształt — podmieniamy na kontraktowy.
    c.Errors.ResponseBuilder = (failures, ctx, statusCode) =>
    {
        var fieldErrors = failures
            .GroupBy(f => char.ToLowerInvariant(f.PropertyName[0]) + f.PropertyName[1..])
            .ToDictionary(g => g.Key, g => g.First().ErrorMessage);
        return new Aj.Api.Core.Error.ErrorResponse(
            statusCode,
            "Bad Request",
            "Validation failed",
            fieldErrors,
            DateTime.Now); // czas lokalny — jak Java
    };
});

// SPA: statyczne pliki + fallback do index.html dla tras nie-API (odpowiednik
// SpaForwardController). /api obsługują endpointy; brak trafienia → 404 (nie fallback).
app.UseDefaultFiles();
app.UseStaticFiles();

// Assety hosta serwowane pod /assets (plugin-sdk.js, plugin-ui.css) — pluginy
// ładują je z tego origin. Współdzielony katalog z Javą (src/main/resources/static/assets),
// więc parytet bez duplikowania plików.
var hostAssets = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", "..", "resources", "static", "assets"));
if (Directory.Exists(hostAssets))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(hostAssets),
        RequestPath = "/assets",
    });
}
// SPA fallback publiczny (jak Java: requestMatchers(!startsWith("/api/")).permitAll()) —
// bez AllowAnonymous trasy nie-API (/, /login) wpadłyby pod globalną autoryzację.
app.MapFallbackToFile("index.html").AllowAnonymous();

app.Run();

// Udostępnione dla testów integracyjnych (WebApplicationFactory<Program>).
public partial class Program;
