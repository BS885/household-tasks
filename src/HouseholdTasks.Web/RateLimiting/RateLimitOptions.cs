namespace HouseholdTasks.Web.RateLimiting;

/// <summary>"At most PermitLimit requests in WindowSeconds seconds, per client address."</summary>
public sealed class RateLimitRule
{
    public int PermitLimit { get; set; }
    public int WindowSeconds { get; set; }
}

/// <summary>
/// The limits, read from the "RateLimiting" section of the configuration. The values below are used
/// when nothing is configured, so a missing setting never means "no protection".
/// </summary>
public sealed class RateLimitOptions
{
    /// <summary>Sign-in: stops fast password guessing.</summary>
    public RateLimitRule Login { get; set; } = new() { PermitLimit = 10, WindowSeconds = 60 };

    /// <summary>Sign-up: it is a rare action, so the limit is strict.</summary>
    public RateLimitRule Register { get; set; } = new() { PermitLimit = 5, WindowSeconds = 60 * 60 };

    /// <summary>Everything that sends an email (forgot password, resend confirmation).</summary>
    public RateLimitRule Email { get; set; } = new() { PermitLimit = 5, WindowSeconds = 15 * 60 };

    /// <summary>Stops the app at startup on a value that would switch the protection off by mistake.</summary>
    public void Validate()
    {
        foreach (var (name, rule) in new[] { ("Login", Login), ("Register", Register), ("Email", Email) })
        {
            if (rule.PermitLimit <= 0 || rule.WindowSeconds <= 0)
            {
                throw new InvalidOperationException(
                    $"RateLimiting:{name} must have PermitLimit and WindowSeconds greater than zero.");
            }
        }
    }
}
