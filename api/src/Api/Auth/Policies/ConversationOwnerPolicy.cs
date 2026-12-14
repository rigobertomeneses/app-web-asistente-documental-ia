using System.Security.Claims;
using Asistente.Api.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Asistente.Api.Auth.Policies;

/// <summary>The caller must be the user who created the conversation. The <c>owner</c> role does not bypass it.</summary>
public sealed class ConversationOwnerRequirement : IAuthorizationRequirement
{
    public static readonly ConversationOwnerRequirement Instance = new();
}

/// <summary>Resource handler: succeeds when the token's <c>sub</c> is the conversation's <c>UserId</c>.</summary>
public sealed class ConversationOwnerHandler : AuthorizationHandler<ConversationOwnerRequirement, Conversation>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ConversationOwnerRequirement requirement, Conversation resource)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (ConversationOwnership.IsOwner(context.User, resource))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}

/// <summary>
/// "Owner of the conversation" as a reusable resource policy. An endpoint loads the conversation (404 when it does not
/// exist) and then asks the authorization service; a failure answers 403 <c>forbidden</c>, as in docs/api.md:
/// <code>
/// var conversation = await db.Conversations.FindAsync([id], ct);
/// if (conversation is null) return ApiErrors.Result(http, 404, "not_found");
/// if (!await authorization.IsConversationOwnerAsync(http.User, conversation))
///     return ApiErrors.Result(http, 403, "forbidden");
/// </code>
/// Code without an <see cref="IAuthorizationService"/> (a use case, a test) can call <see cref="IsOwner"/> directly;
/// both apply the same rule.
/// </summary>
public static class ConversationOwnership
{
    public const string PolicyName = "conversation-owner";

    /// <summary>Registers the handler and the named policy. Safe to call more than once.</summary>
    public static IServiceCollection AddConversationOwnerPolicy(this IServiceCollection services)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAuthorizationHandler, ConversationOwnerHandler>());
        services.AddAuthorizationBuilder()
            .AddPolicy(PolicyName, p => p.RequireAuthenticatedUser().AddRequirements(ConversationOwnerRequirement.Instance));
        return services;
    }

    /// <summary>The user id in the token (<c>sub</c>), or 0 when there is none or it is not a number.</summary>
    public static int UserId(ClaimsPrincipal? user) =>
        int.TryParse(user?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) && id > 0 ? id : 0;

    public static bool IsOwner(ClaimsPrincipal? user, Conversation? conversation)
    {
        var id = UserId(user);
        return id > 0 && conversation is not null && conversation.UserId == id;
    }

    public static async Task<bool> IsConversationOwnerAsync(
        this IAuthorizationService authorization, ClaimsPrincipal user, Conversation conversation)
    {
        ArgumentNullException.ThrowIfNull(authorization);
        var result = await authorization.AuthorizeAsync(user, conversation, PolicyName).ConfigureAwait(false);
        return result.Succeeded;
    }
}
