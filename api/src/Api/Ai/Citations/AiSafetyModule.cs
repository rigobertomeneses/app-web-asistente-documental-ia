using Asistente.Api.Ai.Prompt;
using Asistente.Api.Auth.Policies;
using Asistente.Api.Contracts;

namespace Asistente.Api.Ai.Citations;

/// <summary>
/// AI safety (ADR 0006): the hardened prompt, the citation validator, the injection detector and the
/// conversation-owner policy. Program.cs calls this after <c>AddAnswerModel</c>, so these registrations replace the
/// defaults that module adds with TryAdd.
/// </summary>
public static class AiSafetyModule
{
    public static IServiceCollection AddAiSafety(this IServiceCollection services)
    {
        services.AddSingleton<IPromptBuilder, PromptBuilder>();
        services.AddSingleton<ICitationValidator, QuoteCitationValidator>();
        services.AddSingleton<IInjectionDetector, InjectionDetector>();
        services.AddConversationOwnerPolicy();
        return services;
    }
}
