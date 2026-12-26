using System.Security.Claims;

namespace DigitalBookLibrary.Api.Middleware;

/// <summary>
/// Partition keys for the per-user rate-limit policies.
///
/// The access token carries the user id as <see cref="ClaimTypes.NameIdentifier"/>
/// (emitted as the short <c>nameid</c> claim and mapped back on validation) and as
/// <c>sub</c>. A literal <c>"name_identifier"</c> lookup matched neither form, so
/// the partition silently fell back to the client IP and every user behind one NAT
/// shared a single budget.
///
/// The IP is still the last fallback so an anonymous request is bounded; the
/// rate limiter runs after authentication (<c>Program.cs</c>), so <paramref name="user"/>
/// is populated for a request that presented a valid token.
/// </summary>
public static class RateLimitKeys
{
    /// <summary>User id from the claims, else the client IP, else <c>"anon"</c>.</summary>
    public static string ForUser(ClaimsPrincipal user, string? remoteIp) =>
        user.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? user.FindFirst("sub")?.Value
        ?? remoteIp
        ?? "anon";
}
