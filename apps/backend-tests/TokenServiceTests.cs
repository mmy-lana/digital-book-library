using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace DigitalBookLibrary.Tests;

/// <summary>
/// SEC-05 / SEC-06: access and refresh tokens are signed with the same key,
/// issuer and audience, so only the <c>token_type</c> claim separates them.
/// These tests pin the three rules that keep the two apart:
///  1. an access token is not a refresh token;
///  2. a refresh token is not an access token;
///  3. a legacy access token (no <c>token_type</c> claim) still works.
/// </summary>
public sealed class TokenServiceTests
{
    private const string Key = "unit-test-signing-key-0123456789abcdef0123456789abcdef";
    private const string Issuer = "digital-book-library";
    private const string Audience = "digital-book-library-web";

    private static TokenService NewService(bool secureCookie = false) => NewService(
        new Dictionary<string, string?> { ["Jwt:RefreshCookieSecure"] = secureCookie ? "true" : "false" });

    private static TokenService NewService(IDictionary<string, string?> extra)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Key,
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience
        };
        foreach (KeyValuePair<string, string?> pair in extra)
        {
            settings[pair.Key] = pair.Value;
        }
        return new TokenService(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    }

    private static IConfiguration Config(params (string Key, string? Value)[] pairs)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Jwt:Key"] = Key,
            ["Jwt:Issuer"] = Issuer,
            ["Jwt:Audience"] = Audience
        };
        foreach ((string key, string? value) in pairs)
        {
            settings[key] = value;
        }
        return new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
    }

    private static string SetCookieFor(TokenService service)
    {
        var context = new DefaultHttpContext();
        service.AttachRefreshCookie(context, "v", DateTime.UtcNow.AddDays(1));
        return context.Response.Headers.SetCookie.ToString();
    }

    private static User NewUser(UserRole role = UserRole.Reader) => new()
    {
        Id = Guid.NewGuid().ToString(),
        Email = "reader@example.test",
        DisplayName = "Reader",
        Role = role,
        PasswordHash = "unused-for-token-tests"
    };

    [Fact]
    public void An_access_token_validates_as_an_access_token()
    {
        TokenService tokens = NewService();
        User user = NewUser();

        var (access, _) = tokens.CreateAccessToken(user);
        User? principal = tokens.ValidateAccessToken(access);

        Assert.NotNull(principal);
        Assert.Equal(user.Id, principal!.Id);
        Assert.Equal(UserRole.Reader, principal.Role);
    }

    [Fact]
    public void An_access_token_is_not_accepted_as_a_refresh_token()
    {
        // Before SEC-05 the refresh endpoint validated the token without looking at
        // token_type, so a 15-minute access token could be exchanged for a fresh
        // 7-day refresh session.
        TokenService tokens = NewService();
        var (access, _) = tokens.CreateAccessToken(NewUser());

        Assert.Null(tokens.ValidateRefreshToken(access));
    }

    [Fact]
    public void A_refresh_token_validates_as_a_refresh_token()
    {
        TokenService tokens = NewService();
        User user = NewUser(UserRole.Admin);

        var (refresh, _) = tokens.CreateRefreshToken(user);
        User? principal = tokens.ValidateRefreshToken(refresh);

        Assert.NotNull(principal);
        Assert.Equal(user.Id, principal!.Id);
        Assert.Equal(UserRole.Admin, principal.Role);
    }

    [Fact]
    public void A_refresh_token_is_not_accepted_as_an_access_token()
    {
        // The bearer handler would otherwise accept the 7-day refresh token (which
        // carries the Role claim) wherever an access token is expected; Program.cs
        // rejects it in OnTokenValidated as well.
        TokenService tokens = NewService();
        var (refresh, _) = tokens.CreateRefreshToken(NewUser(UserRole.Admin));

        Assert.Null(tokens.ValidateAccessToken(refresh));
    }

    [Fact]
    public void Tokens_carry_their_token_type_claim()
    {
        TokenService tokens = NewService();
        var handler = new JwtSecurityTokenHandler();

        var (access, _) = tokens.CreateAccessToken(NewUser());
        var (refresh, _) = tokens.CreateRefreshToken(NewUser());

        Assert.Equal(TokenService.AccessTokenType,
            handler.ReadJwtToken(access).Claims.First(c => c.Type == TokenService.TokenTypeClaim).Value);
        Assert.Equal(TokenService.RefreshTokenType,
            handler.ReadJwtToken(refresh).Claims.First(c => c.Type == TokenService.TokenTypeClaim).Value);
    }

    [Fact]
    public void A_legacy_access_token_without_a_token_type_claim_still_validates()
    {
        // Tokens issued before this change have no token_type claim: they are
        // access tokens (a refresh token always carried "refresh").
        User user = NewUser();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key));
        var legacy = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Name, user.DisplayName)
            },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        string token = new JwtSecurityTokenHandler().WriteToken(legacy);

        TokenService tokens = NewService();

        Assert.NotNull(tokens.ValidateAccessToken(token));
        Assert.Null(tokens.ValidateRefreshToken(token));
    }

    [Fact]
    public void A_token_signed_with_another_key_is_rejected()
    {
        TokenService tokens = NewService();
        var (forged, _) = tokens.CreateAccessToken(NewUser());

        TokenService otherKey = new(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "a-different-signing-key-0123456789abcdef0123",
                ["Jwt:Issuer"] = Issuer,
                ["Jwt:Audience"] = Audience
            }).Build());

        Assert.Null(otherKey.ValidateAccessToken(forged));
        Assert.Null(otherKey.ValidateRefreshToken(forged));
    }

    [Fact]
    public void The_refresh_cookie_is_httponly_and_path_scoped_to_the_refresh_endpoint()
    {
        TokenService tokens = NewService();
        var context = new DefaultHttpContext();

        tokens.AttachRefreshCookie(context, "token-value", DateTime.UtcNow.AddDays(7));
        string setCookie = context.Response.Headers.SetCookie.ToString();

        Assert.Contains("refresh_token=token-value", setCookie);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth/refresh", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", setCookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_secure_flag_follows_jwt_refresh_cookie_secure()
    {
        var insecure = new DefaultHttpContext();
        NewService(secureCookie: false).AttachRefreshCookie(insecure, "v", DateTime.UtcNow.AddDays(1));
        Assert.DoesNotContain("secure", insecure.Response.Headers.SetCookie.ToString(),
            StringComparison.OrdinalIgnoreCase);

        var secure = new DefaultHttpContext();
        NewService(secureCookie: true).AttachRefreshCookie(secure, "v", DateTime.UtcNow.AddDays(1));
        Assert.Contains("secure", secure.Response.Headers.SetCookie.ToString(),
            StringComparison.OrdinalIgnoreCase);
    }

    /* ------------------------------------------------------------------ */
    /* SEC-06: Secure by default, relaxed only for explicit Development    */
    /* ------------------------------------------------------------------ */

    [Fact]
    public void Without_an_explicit_setting_the_refresh_cookie_is_secure()
    {
        // No Jwt:RefreshCookieSecure and no environment set at all — the old
        // behaviour was `Secure = false` here, which is what a deployed container
        // that forgot the variable would have used.
        TokenService service = NewService(new Dictionary<string, string?>());

        Assert.True(TokenService.ResolveRefreshCookieSecure(Config()));
        Assert.Contains("secure", SetCookieFor(service), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Only_an_explicit_development_environment_relaxes_the_cookie()
    {
        TokenService development = NewService(new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development"
        });

        Assert.False(TokenService.ResolveRefreshCookieSecure(Config(("ASPNETCORE_ENVIRONMENT", "Development"))));
        Assert.DoesNotContain("secure", SetCookieFor(development), StringComparison.OrdinalIgnoreCase);

        // Anything that is not literally "Development" counts as deployed.
        foreach (string? value in new[] { "Production", "Staging", "developmentx", "", null })
        {
            Assert.True(
                TokenService.ResolveRefreshCookieSecure(Config(("ASPNETCORE_ENVIRONMENT", value))),
                $"ASPNETCORE_ENVIRONMENT={value ?? "<null>"} must keep the cookie Secure");
        }
    }

    [Fact]
    public void An_explicit_setting_wins_over_the_environment()
    {
        Assert.True(TokenService.ResolveRefreshCookieSecure(
            Config(("Jwt:RefreshCookieSecure", "true"), ("ASPNETCORE_ENVIRONMENT", "Development"))));
        Assert.False(TokenService.ResolveRefreshCookieSecure(
            Config(("Jwt:RefreshCookieSecure", "false"), ("ASPNETCORE_ENVIRONMENT", "Production"))));
        // An unparseable value falls back to the environment-based default.
        Assert.True(TokenService.ResolveRefreshCookieSecure(
            Config(("Jwt:RefreshCookieSecure", "yes-please"))));
    }

    [Fact]
    public void The_boot_guard_refuses_an_insecure_cookie_outside_development()
    {
        // Deployed environment with the insecure override → refuse to start.
        Assert.Throws<InvalidOperationException>(() => TokenService.AssertRefreshCookiePolicy(
            Config(("Jwt:RefreshCookieSecure", "false")), isDevelopmentEnvironment: false));

        // The same configuration is fine for local development …
        TokenService.AssertRefreshCookiePolicy(
            Config(("Jwt:RefreshCookieSecure", "false")), isDevelopmentEnvironment: true);

        // … and a deployed environment needs no setting at all (Secure by default).
        TokenService.AssertRefreshCookiePolicy(Config(), isDevelopmentEnvironment: false);
        TokenService.AssertRefreshCookiePolicy(
            Config(("Jwt:RefreshCookieSecure", "true")), isDevelopmentEnvironment: false);
    }
}
