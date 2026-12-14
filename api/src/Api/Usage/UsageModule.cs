using Asistente.Api.Contracts;
using Asistente.Api.UseCases;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Asistente.Api.Usage;

/// <summary>Usage, cost and evaluation reads: the priced recorder, the price table and the owner panel queries.</summary>
public static class UsageModule
{
    public static IServiceCollection AddUsage(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddSingleton(PriceTable.FromConfiguration(configuration));
        // Replaces the provisional recorder AddAnswerModel registers with TryAdd.
        services.Replace(ServiceDescriptor.Scoped<IUsageRecorder, RecordUsage>());
        services.AddScoped<UsageReport>();
        return services;
    }
}
