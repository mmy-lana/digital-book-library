namespace DigitalBookLibrary.Api.Data;

/// <summary>
/// Decides whether the documented demo accounts (and catalog) may be seeded.
///
/// The demo accounts use credentials that are published in the repository
/// (README, seed comments, former login hint), so they are a local-development
/// convenience only. Development seeds them; any other environment does not —
/// and an explicit <c>SEED_DEMO=true</c> outside Development is a configuration
/// error that stops startup (fail closed) instead of quietly creating an
/// administrator account with a known password.
/// </summary>
public static class DemoSeeding
{
    public const string EnvironmentVariable = "SEED_DEMO";

    /// <param name="isDevelopment">True when the hosting environment is literally Development.</param>
    /// <param name="seedDemoFlag">Value of the SEED_DEMO environment variable, if set.</param>
    public static bool Resolve(bool isDevelopment, string? seedDemoFlag)
    {
        var requested = string.Equals(seedDemoFlag?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        if (requested && !isDevelopment)
        {
            throw new InvalidOperationException(
                "SEED_DEMO=true seeds accounts with published demo credentials and is only allowed in the " +
                "Development environment. Unset SEED_DEMO (or run with ASPNETCORE_ENVIRONMENT=Development " +
                "for local demos) and create real accounts instead.");
        }

        return isDevelopment;
    }
}
