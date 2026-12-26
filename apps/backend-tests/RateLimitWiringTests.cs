using Xunit;

namespace DigitalBookLibrary.Tests;

/// <summary>
/// The per-user partition only works if two things in Program.cs stay true: the
/// policy calls <see cref="DigitalBookLibrary.Api.Middleware.RateLimitKeys.ForUser"/>
/// and the rate limiter runs after authentication (ctx.User is anonymous until
/// then). Neither is visible to the unit tests above, so they are pinned here.
/// </summary>
public sealed class RateLimitWiringTests
{
    private static string ProgramSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "apps", "backend", "Program.cs");
            if (File.Exists(candidate)) return File.ReadAllText(candidate);
            dir = dir.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate apps/backend/Program.cs from {AppContext.BaseDirectory}");
    }

    [Fact]
    public void Review_writes_partitions_on_the_user_key_helper()
    {
        var source = ProgramSource();

        Assert.Contains("RateLimitKeys.ForUser(", source);
        Assert.DoesNotContain("\"name_identifier\"", source);
    }

    [Fact]
    public void Rate_limiting_runs_after_authentication()
    {
        var source = ProgramSource();

        var auth = source.IndexOf("app.UseAuthentication();", StringComparison.Ordinal);
        var limiter = source.IndexOf("app.UseRateLimiter();", StringComparison.Ordinal);
        Assert.True(auth >= 0 && limiter >= 0, "expected both middleware calls in Program.cs");
        Assert.True(auth < limiter, "UseRateLimiter() must run after UseAuthentication()");
    }
}
