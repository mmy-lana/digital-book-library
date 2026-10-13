using DigitalBookLibrary.Api.Contracts;
using DigitalBookLibrary.Api.Middleware;
using DigitalBookLibrary.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace DigitalBookLibrary.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<IActionResult> Login([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        var response = await auth.LoginAsync(request, ct);
        return this.EnvelopeOk(response);
    }

    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterRequestDto request, CancellationToken ct)
        => this.EnvelopeOk(await auth.RegisterAsync(request, ct));

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        var refreshToken = Request.Cookies["refresh_token"];
        var response = await auth.RefreshAsync(refreshToken, ct);
        if (response is null) return this.EnvelopeError(401, "UNAUTHORIZED", "Session expired; please sign in again.");
        return this.EnvelopeOk(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var user = await auth.GetCurrentAsync(HttpContext, ct);
        return this.EnvelopeOk(new AuthUserDto(user.Id, user.Email, user.DisplayName, user.Role));
    }
}
