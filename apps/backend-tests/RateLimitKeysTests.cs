using System.Security.Claims;
using DigitalBookLibrary.Api.Middleware;
using Xunit;

namespace DigitalBookLibrary.Tests;

/// <summary>
/// The "review-writes" policy partitions on the authenticated user, not the IP.
/// The lookup used to ask for a literal "name_identifier" claim, which matches
/// neither the <c>nameid</c> the token emits nor the <c>sub</c> it carries, so
/// every request silently fell back to the shared IP bucket.
/// </summary>
public sealed class RateLimitKeysTests
{
    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));

    [Fact]
    public void Uses_the_nameidentifier_claim_the_token_carries()
    {
        var user = Principal(new Claim(ClaimTypes.NameIdentifier, "user-1"));

        Assert.Equal("user-1", RateLimitKeys.ForUser(user, "203.0.113.7"));
    }

    [Fact]
    public void Falls_back_to_sub_when_nameidentifier_is_absent()
    {
        var user = Principal(new Claim("sub", "user-2"));

        Assert.Equal("user-2", RateLimitKeys.ForUser(user, "203.0.113.7"));
    }

    [Fact]
    public void Two_users_behind_one_nat_ip_get_different_partitions()
    {
        var first = Principal(new Claim(ClaimTypes.NameIdentifier, "user-1"));
        var second = Principal(new Claim(ClaimTypes.NameIdentifier, "user-2"));

        Assert.NotEqual(
            RateLimitKeys.ForUser(first, "203.0.113.7"),
            RateLimitKeys.ForUser(second, "203.0.113.7"));
    }

    [Fact]
    public void An_anonymous_request_partitions_on_the_client_ip()
    {
        Assert.Equal("203.0.113.7", RateLimitKeys.ForUser(new ClaimsPrincipal(), "203.0.113.7"));
    }

    [Fact]
    public void Omitted_ip_falls_back_to_anon()
    {
        Assert.Equal("anon", RateLimitKeys.ForUser(new ClaimsPrincipal(), null));
    }

    [Fact]
    public void A_literal_name_identifier_claim_does_not_win_over_a_real_identity()
    {
        var user = Principal(new Claim(ClaimTypes.NameIdentifier, "user-1"), new Claim("name_identifier", "spoofed"));

        Assert.Equal("user-1", RateLimitKeys.ForUser(user, "203.0.113.7"));
    }
}
