using FastEndpoints;

namespace Aj.Api.Features.Health;

/// <summary>
/// GET /api/health → {"status":"UP"} — odpowiednik HealthController w Javie.
/// </summary>
public sealed class HealthEndpoint : EndpointWithoutRequest<HealthResponse>
{
    public override void Configure()
    {
        Get("/api/health");
        AllowAnonymous();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        await Send.OkAsync(new HealthResponse("UP"), ct);
    }
}

public sealed record HealthResponse(string Status);
