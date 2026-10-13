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
    User? ValidateToken(string token);
    void ClearRefreshCookie(HttpContext ctx);
}

public sealed class TokenService(IConfiguration config) : ITokenService
{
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
            new Claim("token_type", "refresh"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(
            issuer: config["Jwt:Issuer"] ?? "digital-book-library",
            audience: config["Jwt:Audience"] ?? "digital-book-library-web",
            claims: claims, expires: expires, signingCredentials: creds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }

    public User? ValidateToken(string token)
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
            var id = principal.FindFirstValue(ClaimTypes.NameIdentifier);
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
        ctx.Response.Cookies.Append("refresh_token", token, new CookieOptions
        {
            HttpOnly = true,
            Secure = false, // dev over http; docker-compose uses http
            SameSite = SameSiteMode.Strict,
            Path = "/api/auth/refresh",
            Expires = expires
        });
    }

    public void ClearRefreshCookie(HttpContext ctx) =>
        ctx.Response.Cookies.Delete("refresh_token", new CookieOptions { Path = "/api/auth/refresh", HttpOnly = true });
}
