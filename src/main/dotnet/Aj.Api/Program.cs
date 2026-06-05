using System.Text.Json;
using Aj.Api.Categories;
using Aj.Api.Core.Error;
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
app.MapFallbackToFile("index.html");

app.Run();

// Udostępnione dla testów integracyjnych (WebApplicationFactory<Program>).
public partial class Program;
