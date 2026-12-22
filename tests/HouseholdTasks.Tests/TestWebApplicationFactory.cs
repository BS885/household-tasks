using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HouseholdTasks.Tests;

// Starts the web app inside a test, with test-only settings.
// Tests that start the app inherit these settings from here, so they live in one place.
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // The app fails fast without a connection string, so tests give it a placeholder.
        // No connection is ever opened, because migrations are off below.
        builder.UseSetting("ConnectionStrings:Default", "Host=localhost;Database=tests");

        // Off explicitly, so the tests do not depend on the default in appsettings.json.
        builder.UseSetting("Database:MigrateOnStartup", "false");

        // The test client talks plain HTTP, and it does not send a "Secure" cookie over HTTP.
        // Same reason as in docker-compose.yml. The real default stays true.
        builder.UseSetting("Auth:SecureCookies", "false");

        // Many tests send lots of requests from the same address. Very high limits keep the rate
        // limiter out of their way. Only RateLimitingTests uses low limits, to test the limiter itself.
        foreach (var name in new[] { "Login", "Register", "Email" })
        {
            builder.UseSetting($"RateLimiting:{name}:PermitLimit", "100000");
        }
    }
}
