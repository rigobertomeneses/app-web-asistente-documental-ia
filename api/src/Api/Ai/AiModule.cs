using System.Globalization;
using System.Threading.RateLimiting;
using Asistente.Api.Ai.Claude;
using Asistente.Api.Ai.Defaults;
using Asistente.Api.Ai.Fake;
using Asistente.Api.Ai.Prompt;
using Asistente.Api.Contracts;
using Asistente.Api.Conversations;
using Asistente.Api.UseCases;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Asistente.Api.Ai;

/// <summary>Answering (T7): the model provider, the prompt, conversations, the ask use case and its rate limit.</summary>
public static class AiModule
{
    /// <summary>Rate-limit policy for <c>POST /conversations/{id}/ask</c>: 20 questions per minute per user.</summary>
    public const string AskPolicy = "ask";
    public const int AskPermitsPerMinute = 20;

    public static IServiceCollection AddAnswerModel(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var options = configuration.GetSection("Ai").Get<AiOptions>() ?? new AiOptions();
        services.AddSingleton(options);

        services.TryAddSingleton<IPromptBuilder, PromptBuilder>();
        var provider = options.Provider.Trim().ToLowerInvariant();
        switch (provider)
        {
            case AiOptions.FakeProvider:
                services.AddSingleton<IAnswerModel, FakeAnswerModel>();
                break;
            case AiOptions.ClaudeProvider:
                services.AddSingleton<IAnswerModel, ClaudeAnswerModel>();
                break;
            default:
                throw new InvalidOperationException(string.Format(
                    CultureInfo.InvariantCulture, "Ai:Provider must be 'fake' or 'claude', not '{0}'.", options.Provider));
        }

        // Defaults registered with TryAdd: AddUsage and AddAiSafety, called after this in Program.cs, replace the
        // recorder and the validator.
        services.TryAddScoped<IUsageRecorder, NullUsageRecorder>();

        services.AddScoped<ConversationService>();
        services.AddScoped<AskQuestionAnswerer>();
        services.AddScoped<AskQuestion>();

        services.Configure<RateLimiterOptions>(o => o.AddPolicy(AskPolicy, http =>
            RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? "anonymous",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = AskPermitsPerMinute,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                })));
        return services;
    }
}
