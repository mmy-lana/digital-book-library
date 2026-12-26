using DigitalBookLibrary.Api.Data;
using Xunit;

namespace DigitalBookLibrary.Tests;

/// <summary>
/// Demo accounts use credentials published in the repository, so they must never
/// be seeded outside the Development environment — and an explicit
/// SEED_DEMO=true elsewhere must stop startup instead of being honoured.
/// </summary>
public sealed class DemoSeedingTests
{
    [Fact]
    public void Development_always_seeds_the_demo_data()
    {
        Assert.True(DemoSeeding.Resolve(isDevelopment: true, seedDemoFlag: null));
        Assert.True(DemoSeeding.Resolve(isDevelopment: true, seedDemoFlag: "true"));
    }

    [Fact]
    public void Production_does_not_seed_the_demo_data()
    {
        Assert.False(DemoSeeding.Resolve(isDevelopment: false, seedDemoFlag: null));
        Assert.False(DemoSeeding.Resolve(isDevelopment: false, seedDemoFlag: "false"));
        Assert.False(DemoSeeding.Resolve(isDevelopment: false, seedDemoFlag: ""));
    }

    [Theory]
    [InlineData("true")]
    [InlineData("TRUE")]
    [InlineData(" true ")]
    public void Production_refuses_the_demo_flag(string flag)
    {
        var error = Assert.Throws<InvalidOperationException>(() => DemoSeeding.Resolve(false, flag));
        Assert.Contains("SEED_DEMO", error.Message);
        Assert.Contains("Development", error.Message);
    }
}
