using System.Net;
using System.Net.Http.Json;
using Asistente.Api.Auth;
using Asistente.Api.Errors;
using Asistente.Api.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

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

    [Theory]
    [InlineData(-10, HttpStatusCode.Unauthorized)]
    [InlineData(10, HttpStatusCode.OK)]
    public async Task An_expired_token_is_rejected_and_a_valid_one_with_the_same_claims_is_not(int minutesFromNow, HttpStatusCode expected)
    {
        using var owner = await SignInAsync(ApiFactory.OwnerEmail);
        var options = Api.Services.GetRequiredService<JwtOptions>();
        var now = DateTime.UtcNow;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now.AddMinutes(-70),
            NotBefore = now.AddMinutes(-70),
            Expires = now.AddMinutes(minutesFromNow),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = owner.User!.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["role"] = "owner",
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(options.SigningKey)), SecurityAlgorithms.HmacSha256),
        });
        using var client = Anonymous();
        client.Http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        using var response = await client.Http.GetAsync(new Uri("/api/v1/me", UriKind.Relative), Ct);

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.Unauthorized)
        {
            var error = await response.Content.ReadFromJsonAsync<ErrorBody>(Ct);
            Assert.Equal("unauthenticated", error?.Code);
        }
    }
}
