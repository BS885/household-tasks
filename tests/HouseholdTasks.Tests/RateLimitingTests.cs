using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Web.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Tests;

// Lets a test pretend to come from a given address: the header X-Test-Ip becomes the client address.
// It exists only in tests. The real app takes the address from the connection.
public class TestClientIpStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue("X-Test-Ip", out var ip))
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(ip.ToString());
            }

            return nextMiddleware(context);
        });
        next(app);
    };
}

// The app with LOW limits (login 3, register 2, email 2), to prove the limiter really blocks.
public class RateLimitedWebApplicationFactory(string connectionString) : RegistrationWebApplicationFactory(connectionString)
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder); // set after the base, so these values win
        builder.UseSetting("RateLimiting:Login:PermitLimit", "3");
        builder.UseSetting("RateLimiting:Register:PermitLimit", "2");
        builder.UseSetting("RateLimiting:Email:PermitLimit", "2");
        builder.ConfigureServices(services => services.AddSingleton<IStartupFilter, TestClientIpStartupFilter>());
    }
}

[Collection("Postgres")]
public class RateLimitingTests(PostgresFixture postgres) : IDisposable
{
    private readonly RateLimitedWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Login_is_blocked_after_the_limit_with_429_and_retry_after()
    {
        var client = _factory.CreateCsrfClient(allowAutoRedirect: true);

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client)).StatusCode); // allowed (wrong password)
        }

        var blocked = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.True(int.Parse(blocked.Headers.GetValues("Retry-After").Single()) > 0);
        using var body = JsonDocument.Parse(await blocked.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("message").GetString()));
    }

    [Fact]
    public async Task Another_address_is_not_affected()
    {
        var first = ClientFrom("10.0.0.1");
        var second = ClientFrom("10.0.0.2");
        for (var i = 0; i < 4; i++)
        {
            await LoginAsync(first);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(first)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(second)).StatusCode); // its own counter
    }

    [Fact]
    public async Task Limits_of_different_actions_are_separate()
    {
        var client = ClientFrom("10.0.0.3");
        for (var i = 0; i < 4; i++)
        {
            await LoginAsync(client);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(client)).StatusCode);

        // Login is used up, but sign-up and the email actions still answer.
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(client)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ForgotAsync(client)).StatusCode);
    }

    [Fact]
    public async Task Register_is_blocked_after_the_limit()
    {
        var client = ClientFrom("10.0.0.4");

        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(client)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await RegisterAsync(client)).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await RegisterAsync(client)).StatusCode);
    }

    [Fact]
    public async Task Forgot_password_and_resend_share_one_limit_and_a_blocked_request_sends_no_email()
    {
        var email = await RegisterApprovedAccountAsync();
        _factory.Emails.Clear();
        var client = ClientFrom("10.0.0.5");

        Assert.Equal(HttpStatusCode.OK, (await ForgotAsync(client, email)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ResendAsync(client, email)).StatusCode); // second of the shared two
        var blocked = await ForgotAsync(client, email);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(2, _factory.Emails.Sent.Count); // the third request did not send anything
    }

    [Fact]
    public void Defaults_are_the_agreed_strict_values()
    {
        var limits = new RateLimitOptions();

        Assert.Equal((10, 60), (limits.Login.PermitLimit, limits.Login.WindowSeconds));
        Assert.Equal((5, 3600), (limits.Register.PermitLimit, limits.Register.WindowSeconds));
        Assert.Equal((5, 900), (limits.Email.PermitLimit, limits.Email.WindowSeconds));
    }

    [Theory]
    [InlineData(0, 60)]
    [InlineData(-1, 60)]
    [InlineData(5, 0)]
    public void A_limit_that_would_switch_protection_off_stops_the_app_at_startup(int permitLimit, int windowSeconds)
    {
        var limits = new RateLimitOptions { Login = new RateLimitRule { PermitLimit = permitLimit, WindowSeconds = windowSeconds } };

        Assert.Throws<InvalidOperationException>(limits.Validate);
    }

    private HttpClient ClientFrom(string ip)
    {
        var client = _factory.CreateCsrfClient(allowAutoRedirect: true);
        client.DefaultRequestHeaders.Add("X-Test-Ip", ip);
        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.com", password = "wrong-password-123" });

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/auth/register",
            new { email = $"x-{Guid.NewGuid():N}@example.com", password = "correct-horse-battery", householdName = "Home" });

    private static Task<HttpResponseMessage> ForgotAsync(HttpClient client, string email = "nobody@example.com") =>
        client.PostAsJsonAsync("/api/auth/forgot-password", new { email });

    private static Task<HttpResponseMessage> ResendAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync("/api/auth/resend-confirmation", new { email });

    // An account that exists, created from an address nobody else uses (so it does not use this test's limits).
    private async Task<string> RegisterApprovedAccountAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var response = await ClientFrom("10.9.9.9").PostAsJsonAsync(
            "/api/auth/register", new { email, password = "correct-horse-battery", householdName = "Home" });
        response.EnsureSuccessStatusCode();
        return email;
    }
}
