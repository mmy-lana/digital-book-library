using System.Security.Claims;

namespace DigitalBookLibrary.Api.Controllers;

public static class ControllerExtensions
{
    public static string CurrentUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub")
        ?? throw new DigitalBookLibrary.Api.Middleware.UnauthorizedAppException();

    public static string? OptionalUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
}
