using Asistente.Api.Contracts;

namespace Asistente.Api.Health;

public static class HealthModule
{
    public static IEndpointRouteBuilder MapHealth(this IEndpointRouteBuilder api)
    {
        api.MapGet("/health", (IServiceProvider services) =>
        {
            var model = services.GetService<IAnswerModel>();
            return Results.Ok(new { status = "ok", provider = model?.Provider ?? "none" });
        }).AllowAnonymous();
        return api;
    }
}
