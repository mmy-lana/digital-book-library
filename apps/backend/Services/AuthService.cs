using DigitalBookLibrary.Api.Contracts;
using System.Security.Claims;
using DigitalBookLibrary.Api.Data;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Repositories;

namespace DigitalBookLibrary.Api.Services;

public interface IAuthService
{
    Task<AuthResponseDto> LoginAsync(LoginRequestDto request, CancellationToken ct);
    Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken ct);
    Task<AuthResponseDto?> RefreshAsync(string? refreshToken, CancellationToken ct);
    Task<User> GetCurrentAsync(HttpContext ctx, CancellationToken ct);
}

public sealed class AuthService(IUserRepository users, ITokenService tokens, IHttpContextAccessor http) : IAuthService
{
    // Precomputed hash used to equalize timing when the account is unknown
    // (prevents account enumeration via response-time side channels).
    private static readonly string TimingDummyHash = DbInitializer.HashPassword("timing-equalizer-dummy");

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto request, CancellationToken ct)
    {
        var user = await users.GetByEmailAsync(request.Email, ct);
        if (user is null)
        {
            _ = DbInitializer.VerifyPassword(request.Password, TimingDummyHash);
            throw new UnauthorizedAppException("Invalid email or password.");
        }
        if (!DbInitializer.VerifyPassword(request.Password, user.PasswordHash))
            throw new UnauthorizedAppException("Invalid email or password.");
        return BuildResponse(user);
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto request, CancellationToken ct)
    {
        if (await users.EmailExistsAsync(request.Email, ct))
            throw new ConflictAppException("EMAIL_EXISTS", "An account with this email already exists.");
        var user = new User
        {
            Email = request.Email.Trim(),
            DisplayName = request.DisplayName.Trim(),
            Role = UserRole.Reader,
            PasswordHash = DbInitializer.HashPassword(request.Password),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await users.AddAsync(user, ct);
        return BuildResponse(user);
    }

    public async Task<AuthResponseDto?> RefreshAsync(string? refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken)) return null;
        // SEC-05: only a token minted as a refresh token may renew a session; an
        // access token presented here used to be accepted and extended a
        // 15-minute credential into a 7-day one.
        var principal = tokens.ValidateRefreshToken(refreshToken);
        if (principal is null) return null;
        var user = await users.GetByIdAsync(principal.Id, ct);
        if (user is null) return null;
        return BuildResponse(user);
    }

    public async Task<User> GetCurrentAsync(HttpContext ctx, CancellationToken ct)
    {
        var id = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.User.FindFirstValue("sub");
        if (string.IsNullOrEmpty(id) || !Guid.TryParse(id, out _))
            throw new UnauthorizedAppException();
        var user = await users.GetByIdAsync(id, ct);
        return user ?? throw new UnauthorizedAppException();
    }

    private AuthResponseDto BuildResponse(User user)
    {
        var (accessToken, accessExpires) = tokens.CreateAccessToken(user);
        var (refreshToken, refreshExpires) = tokens.CreateRefreshToken(user);
        var ctx = http.HttpContext;
        if (ctx is not null) tokens.AttachRefreshCookie(ctx, refreshToken, refreshExpires);
        return new AuthResponseDto(accessToken, new AuthUserDto(user.Id, user.Email, user.DisplayName, user.Role), accessExpires);
    }
}
