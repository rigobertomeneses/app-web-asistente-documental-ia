using System.Security.Claims;
using Asistente.Api.Auth.Policies;
using Asistente.Api.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Asistente.Api.Tests.Security;

public sealed class ConversationOwnerPolicyTests
{
    private static ClaimsPrincipal User(string? sub, string role = "staff")
    {
        var claims = new List<Claim> { new("role", role) };
        if (sub is not null)
        {
            claims.Add(new Claim("sub", sub));
        }
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType: "test"));
    }

    private static Conversation Of(int userId) => new() { Id = 1, UserId = userId, Title = "Honorarios" };

    [Theory]
    [InlineData("7", 7, true)]
    [InlineData("8", 7, false)]
    [InlineData(null, 7, false)]
    [InlineData("abc", 7, false)]
    [InlineData("0", 0, false)]
    public void Only_the_creator_owns_the_conversation(string? sub, int conversationUser, bool expected) =>
        Assert.Equal(expected, ConversationOwnership.IsOwner(User(sub), Of(conversationUser)));

    [Fact]
    public void The_owner_role_does_not_bypass_it() =>
        Assert.False(ConversationOwnership.IsOwner(User("8", role: "owner"), Of(7)));

    [Fact]
    public async Task The_named_policy_allows_the_creator_and_denies_anyone_else()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddConversationOwnerPolicy();
        services.AddConversationOwnerPolicy();
        await using var provider = services.BuildServiceProvider();
        var authorization = provider.GetRequiredService<IAuthorizationService>();

        Assert.True(await authorization.IsConversationOwnerAsync(User("7"), Of(7)));
        Assert.False(await authorization.IsConversationOwnerAsync(User("8"), Of(7)));
        Assert.Single(provider.GetServices<IAuthorizationHandler>().OfType<ConversationOwnerHandler>());
    }
}
