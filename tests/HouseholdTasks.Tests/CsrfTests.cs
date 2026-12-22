using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Tests;

// The anti-CSRF token (spec 12), through real HTTP requests.
// Postgres is needed even for the token endpoint: the encryption keys that protect the token
// are stored in the database (the data_protection_keys table).
[Collection("Postgres")]
public class CsrfTests(PostgresFixture postgres) : IDisposable
{
    private const string AntiforgeryCookieName = "HouseholdTasks.Antiforgery";
    private const string Password = "correct-horse-battery";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    // ---- The token endpoint ----

    [Fact]
    public async Task The_csrf_endpoint_gives_a_token_to_anyone_and_sets_the_antiforgery_cookie()
    {
        var response = await _factory.CreateClient().GetAsync("/api/auth/csrf"); // not signed in

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("token").GetString()));

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AntiforgeryCookieName));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);

        // A token must never be kept by a browser or a proxy.
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    // ---- The protection ----

    [Fact]
    public async Task A_signed_in_user_changing_data_without_a_token_is_refused_and_nothing_changes()
    {
        var client = await SignedInClientAsync("The Cohens");

        var response = await client.SendAsync(SettingsPut("Changed", token: null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The Cohens", await SettingsNameAsync(client));
    }

    [Fact]
    public async Task The_same_request_with_a_valid_token_is_accepted_and_saved()
    {
        var client = await SignedInClientAsync("The Cohens");
        var token = await GetTokenAsync(client);

        var response = await client.SendAsync(SettingsPut("Changed", token));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Changed", await SettingsNameAsync(client));
    }

    [Fact]
    public async Task A_wrong_token_is_refused_and_nothing_changes()
    {
        var client = await SignedInClientAsync("The Cohens");
        await GetTokenAsync(client); // the antiforgery cookie is in place, only the header is wrong

        var response = await client.SendAsync(SettingsPut("Changed", "this-is-not-a-real-token"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The Cohens", await SettingsNameAsync(client));
    }

    [Fact]
    public async Task A_token_of_another_user_is_refused_and_nothing_changes()
    {
        var first = await SignedInClientAsync("House A");
        var second = await SignedInClientAsync("House B");
        var tokenOfFirst = await GetTokenAsync(first);
        await GetTokenAsync(second);

        var response = await second.SendAsync(SettingsPut("Changed by B", tokenOfFirst));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("House B", await SettingsNameAsync(second));
    }

    [Fact]
    public async Task A_token_taken_before_signing_in_is_refused_after_signing_in()
    {
        var email = await CreateConfirmedAccountAsync("The Cohens");
        var client = _factory.CreateCsrfClient();
        var tokenBeforeSignIn = await GetTokenAsync(client);
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password })).EnsureSuccessStatusCode();

        var stale = await client.SendAsync(SettingsPut("Changed", tokenBeforeSignIn));
        var fresh = await client.SendAsync(SettingsPut("Changed", await GetTokenAsync(client)));

        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
        Assert.Equal(HttpStatusCode.OK, fresh.StatusCode); // a new token after signing in works
    }

    [Fact]
    public async Task Every_endpoint_that_changes_data_refuses_a_request_without_a_token()
    {
        var client = await SignedInClientAsync("The Cohens");
        var routes = ChangingRoutes().ToList();

        // The search must really find the endpoints, or this test proves nothing.
        Assert.Contains(routes, r => r.Path == "/api/auth/login");
        Assert.Contains(routes, r => r.Path == "/api/settings" && r.Method == "PUT");

        foreach (var (method, path) in routes)
        {
            var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { }) };
            request.Options.Set(CsrfHandler.SkipCsrf, true);

            var response = await client.SendAsync(request);

            // A request stopped by the anti-CSRF filter is a 400 without a list of "errors".
            // A request that got past the filter would answer something else: a 2xx, or a 400 with
            // the list of errors that its own rules produce (the body here is empty on purpose).
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(
                response.StatusCode == HttpStatusCode.BadRequest && !body.Contains("\"errors\""),
                $"{method} {path} is not protected: it answered {(int)response.StatusCode}.");
        }
    }

    // ---- Helpers ----

    // Every route of the app, under /api, that is not read-only.
    private IEnumerable<(string Method, string Path)> ChangingRoutes()
    {
        var safe = new[] { "GET", "HEAD", "OPTIONS", "TRACE" };
        var endpoints = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        foreach (var endpoint in endpoints)
        {
            var path = "/" + endpoint.RoutePattern.RawText!.TrimStart('/');
            if (!path.StartsWith("/api/"))
            {
                continue;
            }

            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
            foreach (var method in methods.Where(m => !safe.Contains(m, StringComparer.OrdinalIgnoreCase)))
            {
                yield return (method.ToUpperInvariant(), path);
            }
        }
    }

    // A save of the settings. With a token it carries the header. Without one it asks the client not to add it.
    private static HttpRequestMessage SettingsPut(string name, string? token)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/settings")
        {
            Content = JsonContent.Create(new { name, city = "", timeWindows = Array.Empty<object>() })
        };
        if (token is null)
        {
            request.Options.Set(CsrfHandler.SkipCsrf, true);
        }
        else
        {
            request.Headers.Add(CsrfHandler.HeaderName, token);
        }

        return request;
    }

    // Asks the server for a token, like the React app does. The antiforgery cookie is stored by the client.
    private static async Task<string> GetTokenAsync(HttpClient client)
    {
        using var body = JsonDocument.Parse(await client.GetStringAsync("/api/auth/csrf"));
        return body.RootElement.GetProperty("token").GetString()!;
    }

    private static async Task<string?> SettingsNameAsync(HttpClient client)
    {
        using var body = JsonDocument.Parse(await client.GetStringAsync("/api/settings"));
        return body.RootElement.GetProperty("name").GetString();
    }

    // A new household with a confirmed account, signed in. The client adds the token by itself,
    // except for a request that asks to skip it.
    private async Task<HttpClient> SignedInClientAsync(string householdName)
    {
        var email = await CreateConfirmedAccountAsync(householdName);
        var client = _factory.CreateCsrfClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        return client;
    }

    // Registers an approved address, then clicks the link from the email, like a real user.
    private async Task<string> CreateConfirmedAccountAsync(string householdName)
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        (await _factory.CreateCsrfClient().PostAsJsonAsync(
            "/api/auth/register", new { email, password = Password, householdName })).EnsureSuccessStatusCode();
        var body = _factory.Emails.Sent.Last(m => m.To == email).TextBody;
        var link = new Uri(Regex.Match(body, @"https?://\S+").Value).PathAndQuery;
        var confirm = await _factory.CreateCsrfClient().GetAsync(link);
        Assert.Equal("/login?emailConfirmed=1", confirm.Headers.Location?.ToString());
        return email;
    }
}
