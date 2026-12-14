using Asistente.Api.Auth;
using Asistente.Api.Documents;
using Asistente.Api.Errors;
using Asistente.Api.Usage;

namespace Asistente.Api.Endpoints;

/// <summary>Usage, cost and evaluation runs (docs/api.md). Owner only; staff get 403.</summary>
public static class UsageEndpoints
{
    private const int MaxPageSize = 100;

    public static IEndpointRouteBuilder MapUsage(this IEndpointRouteBuilder api)
    {
        ArgumentNullException.ThrowIfNull(api);
        api.MapGet("/usage/summary", SummaryAsync).RequireAuthorization(AuthModule.OwnerOnly);
        api.MapGet("/usage/requests", RequestsAsync).RequireAuthorization(AuthModule.OwnerOnly);
        api.MapGet("/evaluation/runs", RunsAsync).RequireAuthorization(AuthModule.OwnerOnly);
        api.MapGet("/evaluation/runs/{id:int}", RunAsync).RequireAuthorization(AuthModule.OwnerOnly);
        return api;
    }

    private static async Task<IResult> SummaryAsync(
        HttpContext http, UsageReport report, TimeProvider clock, DateTime? from, DateTime? to, CancellationToken ct)
    {
        var range = DayRange.Resolve(from, to, clock.GetUtcNow());
        var errors = RangeErrors(http, range);
        if (errors.Count > 0)
        {
            return ApiErrors.Validation(http, errors);
        }
        return Results.Ok(await report.SummaryAsync(range, ct).ConfigureAwait(false));
    }

    private static async Task<IResult> RequestsAsync(
        HttpContext http, UsageReport report, TimeProvider clock, DateTime? from, DateTime? to, int? page, int? pageSize, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (page is < 1)
        {
            errors["page"] = [Say(http, "La página empieza en 1.", "Page starts at 1.")];
        }
        if (pageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [Say(http, "El tamaño de página va de 1 a 100.", "Page size goes from 1 to 100.")];
        }
        DayRange? range = null;
        if (from.HasValue || to.HasValue)
        {
            var resolved = DayRange.Resolve(from, to, clock.GetUtcNow());
            foreach (var (key, value) in RangeErrors(http, resolved))
            {
                errors[key] = value;
            }
            range = resolved;
        }
        if (errors.Count > 0)
        {
            return ApiErrors.Validation(http, errors);
        }

        var (number, size) = (page ?? 1, pageSize ?? 20);
        var (items, total) = await report.RequestsAsync(range, number, size, ct).ConfigureAwait(false);
        return Results.Ok(new PageOf<UsageRecordDto>(items, number, size, total));
    }

    private static async Task<IResult> RunsAsync(UsageReport report, CancellationToken ct) =>
        Results.Ok(await report.RunsAsync(ct).ConfigureAwait(false));

    private static async Task<IResult> RunAsync(HttpContext http, UsageReport report, int id, CancellationToken ct)
    {
        var run = await report.RunAsync(id, ct).ConfigureAwait(false);
        return run is null ? ApiErrors.Result(http, StatusCodes.Status404NotFound, "not_found") : Results.Ok(run);
    }

    private static Dictionary<string, string[]> RangeErrors(HttpContext http, DayRange range)
    {
        var errors = new Dictionary<string, string[]>();
        if (range.First > range.Last)
        {
            errors["from"] = [Say(http, "La fecha desde no puede ser posterior a la fecha hasta.", "From cannot be after to.")];
        }
        else if (range.Days > DayRange.MaxDays)
        {
            errors["to"] = [Say(http, "El rango admite hasta 366 días.", "The range allows up to 366 days.")];
        }
        return errors;
    }

    private static string Say(HttpContext http, string es, string en) => ApiErrors.IsEnglish(http) ? en : es;
}
