using System.Net;
using System.Net.Http.Json;
using Asistente.Api.Auth;
using Asistente.Api.Errors;
using Asistente.Api.Tests.Infrastructure;

namespace Asistente.Api.Tests.Integration;

public sealed class AuthTests(ApiFactory api) : DatabaseTest(api)
{
    [Fact]
    public async Task Login_returns_a_token_and_the_user()
    {
        using var client = Anonymous();

        using var response = await client.Http.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(ApiFactory.OwnerEmail, Api.Password), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(Ct);
        Assert.NotNull(login);
        Assert.False(string.IsNullOrEmpty(login.AccessToken));
        Assert.True(login.ExpiresAt > DateTime.UtcNow);
        Assert.Equal(ApiFactory.OwnerEmail, login.User.Email);
        Assert.Equal("owner", login.User.Role);
    }

    [Theory]
    [InlineData(ApiFactory.OwnerEmail, "wrong-password")]
    [InlineData("nobody@example.com", null)]
    public async Task Wrong_password_and_unknown_email_get_the_same_401(string email, string? password)
    {
        using var client = Anonymous();

        using var response = await client.Http.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password ?? Api.Password), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
        Assert.Equal("invalid_credentials", error?.Code);
    }

    [Fact]
    public async Task Me_returns_the_signed_in_user()
    {
        using var staff = await SignInAsync(ApiFactory.StaffEmail);

        var me = await staff.Http.GetFromJsonAsync<UserDto>("/api/v1/me", Ct);

        Assert.NotNull(me);
        Assert.Equal(ApiFactory.StaffEmail, me.Email);
        Assert.Equal("staff", me.Role);
        Assert.Equal(staff.User!.Id, me.Id);
    }

    [Theory]
    [InlineData("/api/v1/me")]
    [InlineData("/api/v1/documents")]
    [InlineData("/api/v1/conversations")]
    public async Task Without_a_token_the_api_answers_401_unauthenticated(string path)
    {
        using var client = Anonymous();

        using var response = await client.Http.GetAsync(new Uri(path, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
        Assert.Equal("unauthenticated", error?.Code);
    }
}
