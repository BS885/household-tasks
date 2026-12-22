using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Mvc.Testing;

namespace HouseholdTasks.Tests;

// GET and PUT /api/settings through real HTTP requests, a real cookie and a real Postgres.
[Collection("Postgres")]
public class SettingsApiTests(PostgresFixture postgres) : IDisposable
{
    private const string Password = "correct-horse-battery";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    // ---- Who may use it ----

    [Fact]
    public async Task Without_signing_in_both_calls_are_unauthorized()
    {
        var client = NewClient();

        var get = await client.GetAsync("/api/settings");
        var put = await PutAsync(client, "Home", "");

        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, put.StatusCode);
    }

    // ---- Reading ----

    [Fact]
    public async Task A_new_household_has_its_name_and_four_empty_windows_in_order()
    {
        var client = await SignedInClientAsync("The Cohens");

        using var settings = await GetSettingsAsync(client);

        Assert.Equal("The Cohens", settings.RootElement.GetProperty("name").GetString());
        Assert.Equal("", settings.RootElement.GetProperty("city").GetString());
        var windows = settings.RootElement.GetProperty("timeWindows").EnumerateArray().ToList();
        Assert.Equal(
            ["Main", "Evening", "FridayAndHolidayEve", "SaturdayNight"],
            windows.Select(w => w.GetProperty("type").GetString()));
        Assert.All(windows, w =>
        {
            Assert.Equal(JsonValueKind.Null, w.GetProperty("startTime").ValueKind);
            Assert.Equal(JsonValueKind.Null, w.GetProperty("endTime").ValueKind);
        });
    }

    // ---- Saving ----

    [Fact]
    public async Task Saved_settings_come_back_with_times_as_text_and_the_answer_matches_a_new_read()
    {
        var client = await SignedInClientAsync();

        var put = await PutAsync(client, "Home sweet home", "Jerusalem",
            Window("Main", "08:00:00", "20:00:00"),
            Window("Evening", "18:00:00", "22:00:00"),
            Window("SaturdayNight", null, "23:00:00"));
        var get = await client.GetAsync("/api/settings");

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal(await put.Content.ReadAsStringAsync(), await get.Content.ReadAsStringAsync());
        using var settings = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
        Assert.Equal("Home sweet home", settings.RootElement.GetProperty("name").GetString());
        Assert.Equal("Jerusalem", settings.RootElement.GetProperty("city").GetString());
        var main = WindowOf(settings, "Main");
        Assert.Equal("08:00:00", main.GetProperty("startTime").GetString());
        Assert.Equal("20:00:00", main.GetProperty("endTime").GetString());
        var saturday = WindowOf(settings, "SaturdayNight");
        Assert.Equal(JsonValueKind.Null, saturday.GetProperty("startTime").ValueKind);
        Assert.Equal("23:00:00", saturday.GetProperty("endTime").GetString());
        Assert.Equal(JsonValueKind.Null, WindowOf(settings, "FridayAndHolidayEve").GetProperty("endTime").ValueKind);
    }

    [Fact]
    public async Task Name_and_city_are_saved_without_the_spaces_around_them()
    {
        var client = await SignedInClientAsync();

        await PutAsync(client, "  Cohen family  ", "  Haifa ");

        using var settings = await GetSettingsAsync(client);
        Assert.Equal("Cohen family", settings.RootElement.GetProperty("name").GetString());
        Assert.Equal("Haifa", settings.RootElement.GetProperty("city").GetString());
    }

    [Fact]
    public async Task A_window_that_was_not_sent_stays_as_it_was()
    {
        var client = await SignedInClientAsync();
        await PutAsync(client, "Home", "",
            Window("Main", "08:00:00", "20:00:00"),
            Window("Evening", "18:00:00", "22:00:00"));

        await PutAsync(client, "Home", "", Window("Main", "09:00:00", "19:00:00"));

        using var settings = await GetSettingsAsync(client);
        Assert.Equal("09:00:00", WindowOf(settings, "Main").GetProperty("startTime").GetString());
        Assert.Equal("18:00:00", WindowOf(settings, "Evening").GetProperty("startTime").GetString());
    }

    [Fact]
    public async Task A_window_sent_with_empty_times_is_cleared()
    {
        var client = await SignedInClientAsync();
        await PutAsync(client, "Home", "", Window("Main", "08:00:00", "20:00:00"));

        var clear = await PutAsync(client, "Home", "", Window("Main", null, null));

        Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
        using var settings = await GetSettingsAsync(client);
        Assert.Equal(JsonValueKind.Null, WindowOf(settings, "Main").GetProperty("startTime").ValueKind);
        Assert.Equal(JsonValueKind.Null, WindowOf(settings, "Main").GetProperty("endTime").ValueKind);
    }

    // ---- Refusing bad input ----

    [Fact]
    public async Task Errors_come_back_as_codes_under_the_field_they_belong_to()
    {
        var client = await SignedInClientAsync();

        var response = await PutAsync(client, " ", new string('a', 101),
            Window("Main", "20:00:00", "08:00:00"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("HouseholdNameRequired", ErrorCodes(body, "Name"));
        Assert.Equal("CityTooLong", ErrorCodes(body, "City"));
        Assert.Equal("WindowStartMustBeBeforeEnd", ErrorCodes(body, "TimeWindows"));
    }

    [Fact]
    public async Task Saturday_night_with_a_start_time_is_refused()
    {
        var client = await SignedInClientAsync();

        var response = await PutAsync(client, "Home", "", Window("SaturdayNight", "21:00:00", "23:00:00"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("SaturdayNightStartNotAllowed",
            ErrorCodes(await response.Content.ReadAsStringAsync(), "TimeWindows"));
    }

    [Fact]
    public async Task A_window_without_a_type_or_with_an_unknown_type_is_refused()
    {
        var client = await SignedInClientAsync();

        var withoutType = await client.PutAsJsonAsync("/api/settings", new
        {
            name = "Home",
            city = "",
            timeWindows = new[] { new { startTime = "08:00:00", endTime = "20:00:00" } }
        });
        var unknownType = await PutAsync(client, "Home", "", Window("NotARealWindow", "08:00:00", "20:00:00"));

        Assert.Equal(HttpStatusCode.BadRequest, withoutType.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknownType.StatusCode);
    }

    [Fact]
    public async Task A_refused_request_changes_nothing()
    {
        var client = await SignedInClientAsync();
        await PutAsync(client, "Before", "Haifa", Window("Main", "08:00:00", "20:00:00"));

        var refused = await PutAsync(client, "After", "Eilat", Window("Main", "20:00:00", "08:00:00"));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        using var settings = await GetSettingsAsync(client);
        Assert.Equal("Before", settings.RootElement.GetProperty("name").GetString());
        Assert.Equal("Haifa", settings.RootElement.GetProperty("city").GetString());
        Assert.Equal("08:00:00", WindowOf(settings, "Main").GetProperty("startTime").GetString());
    }

    // ---- Households are separate ----

    [Fact]
    public async Task One_household_cannot_see_or_change_the_settings_of_another()
    {
        var clientA = await SignedInClientAsync("House A");
        var clientB = await SignedInClientAsync("House B");
        await PutAsync(clientA, "House A", "Haifa", Window("Main", "08:00:00", "20:00:00"));

        // B sees only its own settings, which A's save did not touch.
        using (var seenByB = await GetSettingsAsync(clientB))
        {
            Assert.Equal("House B", seenByB.RootElement.GetProperty("name").GetString());
            Assert.Equal("", seenByB.RootElement.GetProperty("city").GetString());
            Assert.Equal(JsonValueKind.Null, WindowOf(seenByB, "Main").GetProperty("endTime").ValueKind);
        }

        // B tries to aim at another household by sending an id of its own: the field is ignored.
        var attack = await clientB.PutAsJsonAsync("/api/settings", new
        {
            name = "Changed by B",
            city = "Eilat",
            householdId = 1,
            timeWindows = new[] { new { type = "Evening", startTime = "18:00:00", endTime = "22:00:00" } }
        });
        Assert.Equal(HttpStatusCode.OK, attack.StatusCode);

        using var seenByA = await GetSettingsAsync(clientA);
        Assert.Equal("House A", seenByA.RootElement.GetProperty("name").GetString());
        Assert.Equal("Haifa", seenByA.RootElement.GetProperty("city").GetString());
        Assert.Equal("08:00:00", WindowOf(seenByA, "Main").GetProperty("startTime").GetString());
        Assert.Equal(JsonValueKind.Null, WindowOf(seenByA, "Evening").GetProperty("endTime").ValueKind);

        using var seenByBAgain = await GetSettingsAsync(clientB);
        Assert.Equal("Changed by B", seenByBAgain.RootElement.GetProperty("name").GetString());
        Assert.Equal("22:00:00", WindowOf(seenByBAgain, "Evening").GetProperty("endTime").GetString());
    }

    // ---- Helpers ----

    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    // One window of a request. Times are text, or null for an empty time.
    private static object Window(string type, string? start, string? end) =>
        new { type, startTime = start, endTime = end };

    private static Task<HttpResponseMessage> PutAsync(
        HttpClient client, string name, string city, params object[] windows) =>
        client.PutAsJsonAsync("/api/settings", new { name, city, timeWindows = windows });

    private static async Task<JsonDocument> GetSettingsAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/settings");
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static JsonElement WindowOf(JsonDocument settings, string type) =>
        settings.RootElement.GetProperty("timeWindows").EnumerateArray()
            .Single(w => w.GetProperty("type").GetString() == type);

    // The error codes under one field name of the 400 answer.
    private static string ErrorCodes(string body, string field)
    {
        using var json = JsonDocument.Parse(body);
        var codes = json.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray();
        return string.Join(",", codes.Select(c => c.GetString()).Order());
    }

    // A new household with a confirmed account, signed in with its own cookie.
    private async Task<HttpClient> SignedInClientAsync(string householdName = "Home")
    {
        var email = await CreateConfirmedAccountAsync(householdName);
        var client = NewClient();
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

        var register = await NewClient().PostAsJsonAsync(
            "/api/auth/register", new { email, password = Password, householdName });
        register.EnsureSuccessStatusCode();

        var body = _factory.Emails.Sent.Last(m => m.To == email).TextBody;
        var link = new Uri(Regex.Match(body, @"https?://\S+").Value).PathAndQuery;
        var confirm = await NewClient().GetAsync(link);
        Assert.Equal("/login?emailConfirmed=1", confirm.Headers.Location?.ToString());
        return email;
    }
}
