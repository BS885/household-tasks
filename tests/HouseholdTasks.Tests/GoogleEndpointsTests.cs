using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HouseholdTasks.Tests;

// The two Google endpoints without talking to Google: the app only builds the address to send the
// browser to. The full trip through Google is tried by hand.
public class GoogleEndpointsTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    // We want to look at the redirect itself, not follow it.
    internal static readonly WebApplicationFactoryClientOptions NoRedirects = new() { AllowAutoRedirect = false };

    [Fact]
    public async Task Start_without_google_settings_redirects_to_the_login_page_with_a_failure_flag()
    {
        var client = factory.CreateClient(NoRedirects);

        var response = await client.GetAsync("/api/auth/google/start");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login?google=0", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Callback_without_a_google_answer_redirects_to_the_login_page_and_signs_nobody_in()
    {
        var client = factory.CreateClient(NoRedirects);

        var callback = await client.GetAsync("/api/auth/google/callback");
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Redirect, callback.StatusCode);
        Assert.Equal("/login?google=0", callback.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }
}

// Needs a real database: starting the trip to Google stores encryption keys (Data Protection) in it.
[Collection("Postgres")]
public class GoogleStartConfiguredTests(PostgresFixture postgres) : IDisposable
{
    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Start_with_google_settings_redirects_to_google_with_our_client_id_and_callback()
    {
        var configured = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Authentication:Google:ClientId", "test-client-id");
            builder.UseSetting("Authentication:Google:ClientSecret", "test-client-secret");
        });
        var client = configured.CreateClient(GoogleEndpointsTests.NoRedirects);

        var response = await client.GetAsync("/api/auth/google/start");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.Equal("accounts.google.com", location.Host);
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        Assert.Equal("test-client-id", query["client_id"]);
        // This exact address must be written in the Google console as an Authorized redirect URI.
        Assert.EndsWith("/signin-google", query["redirect_uri"]);
        // The "state" protects against a forged answer. It must always be present.
        Assert.False(string.IsNullOrEmpty(query["state"]));
    }
}
