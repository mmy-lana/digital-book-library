using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using Microsoft.IdentityModel.Tokens;

namespace DigitalBookLibrary.Api.Services;

public interface ITokenService
{
    (string token, DateTime expiresAtUtc) CreateAccessToken(User user);
    (string token, DateTime expiresAtUtc) CreateRefreshToken(User user);
    void AttachRefreshCookie(HttpContext ctx, string token, DateTime expires);
    /// <summary>Validates an ACCESS token; a refresh token is rejected (SEC-05).</summary>
    User? ValidateAccessToken(string token);
    /// <summary>Validates a REFRESH token; anything else is rejected (SEC-05).</summary>
    User? ValidateRefreshToken(string token);
    void ClearRefreshCookie(HttpContext ctx);
}

public sealed class TokenService(IConfiguration config) : ITokenService
{
    /**
     * SEC-05: access and refresh tokens are signed with the same key, issuer and
     * audience, so only a claim can tell them apart — and that claim must be
     * checked on both paths:
     *  - `POST /api/auth/refresh` used to accept ANY valid token, so a 15-minute
     *    access token could be exchanged for a fresh 7-day refresh session.
     *  - JwtBearer validates signature/issuer/audience/lifetime only, so a
     *    refresh token (7 days, carries the Role claim) presented as
     *    `Authorization: Bearer` was accepted as an access token; Program.cs
     *    now rejects `token_type=refresh` in OnTokenValidated.
     *
     * Access tokens minted before this change carry no `token_type` claim and
     * are treated as access tokens (they cannot be refresh tokens), which keeps
     * already-issued 15-minute tokens working through a deploy.
     */
    public const string TokenTypeClaim = "token_type";
    public const string AccessTokenType = "access";
    public const string RefreshTokenType = "refresh";

    private const string RefreshCookieName = "refresh_token";
    private const string RefreshCookiePath = "/api/auth/refresh";

    public (string, DateTime) CreateAccessToken(User user)
    {
        var expires = DateTime.UtcNow.AddMinutes(15);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(TokenTypeClaim, AccessTokenType),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "digital-book-library",
            audience: config["Jwt:Audience"] ?? "digital-book-library-web",
            claims: claims, expires: expires, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public (string, DateTime) CreateRefreshToken(User user)
    {
        var expires = DateTime.UtcNow.AddDays(7);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(TokenTypeClaim, RefreshTokenType),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "digital-book-library",
            audience: config["Jwt:Audience"] ?? "digital-book-library-web",
            claims: claims, expires: expires, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public User? ValidateAccessToken(string token) => Validate(token, expectRefresh: false);

    public User? ValidateRefreshToken(string token) => Validate(token, expectRefresh: true);

    private User? Validate(string token, bool expectRefresh)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidIssuer = config["Jwt:Issuer"] ?? "digital-book-library",
                ValidAudience = config["Jwt:Audience"] ?? "digital-book-library-web",
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            }, out _);

            var tokenType = principal.FindFirstValue(TokenTypeClaim);
            var isRefreshToken = string.Equals(tokenType, RefreshTokenType, StringComparison.Ordinal);

            if (expectRefresh && !isRefreshToken) return null;
            if (!expectRefresh && isRefreshToken) return null;

            var id = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
            var role = principal.FindFirstValue(ClaimTypes.Role);
            var email = principal.FindFirstValue(ClaimTypes.Email);
            var name = principal.FindFirstValue(ClaimTypes.Name);
            if (id is null || role is null) return null;
            return new User { Id = id, Role = Enum.Parse<UserRole>(role), Email = email ?? "", DisplayName = name ?? "" };
        }
        catch
        {
            return null;
        }
    }

    public void AttachRefreshCookie(HttpContext ctx, string token, DateTime expires)
    {
        ctx.Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            // SEC-06: the cookie used to be hard-coded `Secure = false` (local
            // development runs over http). It is now Secure by default and only
            // relaxed for an explicitly configured local development environment
            // (see ResolveRefreshCookieSecure / AssertRefreshCookiePolicy).
            Secure = ResolveRefreshCookieSecure(config),
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            Expires = expires
        });
    }

    /**
     * SEC-06: should the refresh cookie carry the `Secure` attribute?
     *
     * Resolution order:
     *  1. an explicit `Jwt:RefreshCookieSecure` value wins (true/false);
     *  2. otherwise the cookie is Secure **unless** this really is local development.
     *
     * "Local development" means the hosting environment is literally `Development`
     * (ASPNETCORE_ENVIRONMENT / DOTNET_ENVIRONMENT, the same signal
     * `IHostEnvironment.IsDevelopment()` uses). Unset or anything else — Production,
     * Staging, a typo — is treated as deployed, so the cookie is Secure. The old
     * default (`false`) meant a TLS deployment silently sent the refresh token
     * without the attribute unless somebody remembered to set it.
     */
    public static bool ResolveRefreshCookieSecure(IConfiguration configuration)
    {
        if (bool.TryParse(configuration["Jwt:RefreshCookieSecure"], out var configured))
        {
            return configured;
        }

        return !IsLocalDevelopmentEnvironment(configuration);
    }

    /**
     * SEC-06 boot guard: `Jwt:RefreshCookieSecure=false` is only accepted in
     * Development. Outside it the application refuses to start, mirroring the
     * signing-key guard in Program.cs — an explicit insecure value in a deployed
     * environment is a configuration mistake, not a choice.
     */
    public static void AssertRefreshCookiePolicy(IConfiguration configuration, bool isDevelopmentEnvironment)
    {
        if (isDevelopmentEnvironment)
        {
            return;
        }

        if (bool.TryParse(configuration["Jwt:RefreshCookieSecure"], out var configured) && !configured)
        {
            throw new InvalidOperationException(
                "Jwt:RefreshCookieSecure=false is only allowed in the Development environment. " +
                "Remove the setting (the refresh cookie is Secure by default) or set it to true.");
        }
    }

    private static bool IsLocalDevelopmentEnvironment(IConfiguration configuration)
    {
        var environment =
            configuration["ASPNETCORE_ENVIRONMENT"]
            ?? configuration["DOTNET_ENVIRONMENT"]
            ?? configuration["EnvironmentName"];

        return string.Equals(environment?.Trim(), "Development", StringComparison.OrdinalIgnoreCase);
    }

    public void ClearRefreshCookie(HttpContext ctx) =>
        ctx.Response.Cookies.Delete(RefreshCookieName, new CookieOptions { Path = RefreshCookiePath, HttpOnly = true });
}
