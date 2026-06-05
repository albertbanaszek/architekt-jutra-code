using System.Text.Json;
using Aj.Api.Data;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

// FastEndpoints (REPR — zamiast klasycznych kontrolerów).
builder.Services.AddFastEndpoints();

// EF Core + Npgsql na osobną bazę .NET (aj_dotnet). Interceptor audytu ustawia
// created_at/updated_at (odpowiednik @CreatedDate/@Version w Javie).
builder.Services.AddSingleton<AuditInterceptor>();
builder.Services.AddDbContext<AjDbContext>((sp, opt) =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default"))
       .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));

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

// FastEndpoints — camelCase JSON, by kontrakt zgadzał się z backendem Java.
// (Java/Jackson serializuje camelCase: photoUrl, pluginData, createdAt — to część kontraktu.)
app.UseFastEndpoints(c =>
{
    c.Serializer.Options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
});

// SPA: statyczne pliki + fallback do index.html dla tras nie-API (odpowiednik
// SpaForwardController). /api obsługują endpointy; brak trafienia → 404 (nie fallback).
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();

// Udostępnione dla testów integracyjnych (WebApplicationFactory<Program>).
public partial class Program;
