using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace HouseholdTasks.Web.RateLimiting;

/// <summary>The names used in [EnableRateLimiting("...")] on the endpoints.</summary>
public static class RateLimitPolicies
{
    public const string Login = "login";
    public const string Register = "register";
    public const string Email = "email";
}

public static class RateLimitingServiceCollectionExtensions
{
    private const string TooManyRequestsMessage = "בוצעו יותר מדי ניסיונות. יש לנסות שוב מאוחר יותר.";

    public static IServiceCollection AddRateLimiting(this IServiceCollection services, RateLimitOptions limits)
    {
        limits.Validate();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // The answer when the limit is exceeded: 429, a Hebrew message, and Retry-After
            // (how many seconds to wait), so the React app can tell the user.
            options.OnRejected = async (context, cancellationToken) =>
            {
                var response = context.HttpContext.Response;
                response.StatusCode = StatusCodes.Status429TooManyRequests;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds))
                        .ToString(CultureInfo.InvariantCulture);
                }

                await response.WriteAsJsonAsync(new { message = TooManyRequestsMessage }, cancellationToken);
            };

            AddFixedWindowPolicy(options, RateLimitPolicies.Login, limits.Login);
            AddFixedWindowPolicy(options, RateLimitPolicies.Register, limits.Register);
            AddFixedWindowPolicy(options, RateLimitPolicies.Email, limits.Email);
        });

        return services;
    }

    // Each client address gets its own counter, separately for each policy.
    private static void AddFixedWindowPolicy(RateLimiterOptions options, string name, RateLimitRule rule) =>
        options.AddPolicy(name, httpContext => RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rule.PermitLimit,
                Window = TimeSpan.FromSeconds(rule.WindowSeconds),
                QueueLimit = 0, // over the limit means rejected now, not waiting in a queue
            }));
}
