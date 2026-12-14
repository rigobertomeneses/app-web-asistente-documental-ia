using System.Security.Claims;
using System.Text;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Errors;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Asistente.Api.Auth;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "asistente-documental";
    public string Audience { get; set; } = "asistente-documental-panel";

    /// <summary>At least 32 characters. Comes from user-secrets or <c>Jwt__SigningKey</c>; never from the repository.</summary>
    public string SigningKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 60;
}

public sealed record LoginRequest(string? Email, string? Password);

public sealed record UserDto(int Id, string Name, string Email, string Role);

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAt, UserDto User);

public static class AuthModule
{
    public const string OwnerOnly = "owner-only";

    public static IServiceCollection AddApiAuth(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var options = configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(options.SigningKey))
        {
            if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            {
                throw new InvalidOperationException("Jwt:SigningKey is required outside Development (user-secrets or Jwt__SigningKey).");
            }
            // Development only: a random key per process, so tokens die with the process and nothing lives in the repo.
            options.SigningKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        }
        if (options.SigningKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must have at least 32 characters.");
        }

        services.AddSingleton(options);
        services.AddSingleton<TokenService>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddHttpContextAccessor();
        services.AddScoped<CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = options.Issuer,
                ValidAudience = options.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)),
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = JwtRegisteredClaimNames.Sub,
                RoleClaimType = "role",
            };
        });
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(OwnerOnly, p => p.RequireRole(Roles.Owner));
        return services;
    }

    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder api)
    {
        api.MapPost("/auth/login", LoginAsync).AllowAnonymous();
        api.MapGet("/me", async (CurrentUser me, AppDbContext db, CancellationToken ct) =>
        {
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == me.Id, ct).ConfigureAwait(false);
            return user is null ? Results.Unauthorized() : Results.Ok(ToDto(user));
        });
        return api;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest body, HttpContext http, AppDbContext db, IPasswordHasher<User> hasher, TokenService tokens, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(body.Email))
        {
            errors["email"] = [ApiErrors.IsEnglish(http) ? "Email is required." : "El correo es obligatorio."];
        }
        if (string.IsNullOrEmpty(body.Password))
        {
            errors["password"] = [ApiErrors.IsEnglish(http) ? "Password is required." : "La contraseña es obligatoria."];
        }
        if (errors.Count > 0)
        {
            return ApiErrors.Validation(http, errors);
        }

        var email = body.Email!.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct).ConfigureAwait(false);
        // Same answer for unknown email and wrong password, so the endpoint does not reveal which accounts exist.
        if (user is null || hasher.VerifyHashedPassword(user, user.PasswordHash, body.Password!) == PasswordVerificationResult.Failed)
        {
            return ApiErrors.Result(http, StatusCodes.Status401Unauthorized, "invalid_credentials");
        }

        var (token, expiresAt) = tokens.Create(user);
        return Results.Ok(new LoginResponse(token, expiresAt, ToDto(user)));
    }

    public static UserDto ToDto(User u) => new(u.Id, u.Name, u.Email, u.Role);
}

public sealed class TokenService(JwtOptions options, TimeProvider clock)
{
    public (string Token, DateTime ExpiresAt) Create(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(options.AccessTokenMinutes);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                [JwtRegisteredClaimNames.Email] = user.Email,
                ["name"] = user.Name,
                ["role"] = user.Role,
            },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.SigningKey)), SecurityAlgorithms.HmacSha256),
        };
        return (new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}

/// <summary>The caller, read from the token. Every per-user query filters by <see cref="Id"/>.</summary>
public sealed class CurrentUser(IHttpContextAccessor accessor)
{
    private ClaimsPrincipal Principal => accessor.HttpContext?.User ?? new ClaimsPrincipal();

    public int Id => int.TryParse(Principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var id) ? id : 0;

    public string Role => Principal.FindFirstValue("role") ?? "";

    public bool IsOwner => Role == Roles.Owner;
}
