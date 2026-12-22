using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// Sign-in and sign-out through real HTTP requests and a real cookie, on a real Postgres.
[Collection("Postgres")]
public class LoginTests(PostgresFixture postgres) : IDisposable
{
    private const string Password = "correct-horse-battery";
    private const string CookieName = ".AspNetCore.Identity.Application";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Full_circle_register_confirm_login_and_me_returns_the_right_household()
    {
        var email = await CreateConfirmedAccountAsync("The Cohens");
        var client = NewClient();

        var login = await LoginAsync(client, email, Password);
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using var body = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(email, body.RootElement.GetProperty("email").GetString());
        Assert.Equal("The Cohens", body.RootElement.GetProperty("householdName").GetString());
    }

    [Fact]
    public async Task Each_user_sees_only_their_own_household()
    {
        var emailA = await CreateConfirmedAccountAsync("House A");
        var emailB = await CreateConfirmedAccountAsync("House B");
        var clientA = NewClient();
        var clientB = NewClient();
        await LoginAsync(clientA, emailA, Password);
        await LoginAsync(clientB, emailB, Password);

        Assert.Equal("House A", await HouseholdNameAsync(clientA));
        Assert.Equal("House B", await HouseholdNameAsync(clientB));
    }

    [Fact]
    public async Task Signing_up_while_already_signed_in_still_works_and_looks_the_same()
    {
        // The write guard must not block account creation for someone who has a cookie already.
        var existing = await CreateConfirmedAccountAsync("House A");
        var client = NewClient();
        await LoginAsync(client, existing, Password);
        var newEmail = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = newEmail, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var approved = await client.PostAsJsonAsync(
            "/api/auth/register", new { email = newEmail, password = Password, householdName = "House B" });
        var notApproved = await client.PostAsJsonAsync(
            "/api/auth/register", new { email = $"x-{Guid.NewGuid():N}@example.com", password = Password, householdName = "House C" });

        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        Assert.Equal(await notApproved.Content.ReadAsStringAsync(), await approved.Content.ReadAsStringAsync());
        await using var check = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.True(await check.Users.AnyAsync(u => u.Email == newEmail));
    }

    [Fact]
    public async Task Cookie_is_http_only_and_same_site_lax()
    {
        var email = await CreateConfirmedAccountAsync("Home");

        var login = await LoginAsync(NewClient(), email, Password);

        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(CookieName));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", cookie, StringComparison.OrdinalIgnoreCase); // it survives closing the browser
    }

    [Fact]
    public async Task Every_kind_of_failure_gets_the_same_answer_and_no_cookie()
    {
        var confirmed = await CreateConfirmedAccountAsync("Home");
        var unconfirmed = await RegisterApprovedAsync(); // never clicked the link

        var wrongPassword = await LoginAsync(NewClient(), confirmed, "wrong-password-123");
        var unknown = await LoginAsync(NewClient(), $"nobody-{Guid.NewGuid():N}@example.com", Password);
        var notConfirmed = await LoginAsync(NewClient(), unconfirmed, Password);

        foreach (var response in new[] { wrongPassword, unknown, notConfirmed })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(response.Headers.Contains("Set-Cookie"));
        }

        var expected = await wrongPassword.Content.ReadAsStringAsync();
        Assert.Equal(expected, await unknown.Content.ReadAsStringAsync());
        Assert.Equal(expected, await notConfirmed.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Email_capitals_and_spaces_do_not_matter_when_signing_in()
    {
        var email = await CreateConfirmedAccountAsync("Home");

        var response = await LoginAsync(NewClient(), $"  {email.ToUpperInvariant()} ", Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_login_input_is_rejected()
    {
        var response = await LoginAsync(NewClient(), "not-an-email", "");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Me_without_signing_in_is_unauthorized()
    {
        var response = await NewClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); // 401, not a redirect to a login page
    }

    [Fact]
    public async Task A_forged_cookie_is_unauthorized()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", $"{CookieName}=this-is-not-a-real-ticket");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task After_logout_me_is_unauthorized()
    {
        var email = await CreateConfirmedAccountAsync("Home");
        var client = NewClient();
        await LoginAsync(client, email, Password);

        var logout = await client.PostAsync("/api/auth/logout", content: null);
        var me = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }

    [Fact]
    public async Task Resetting_the_password_signs_out_the_old_session_immediately()
    {
        var email = await CreateConfirmedAccountAsync("Home");
        var oldSession = NewClient();
        await LoginAsync(oldSession, email, Password);
        Assert.Equal(HttpStatusCode.OK, (await oldSession.GetAsync("/api/auth/me")).StatusCode);

        await ResetPasswordAsync(email, "a-brand-new-password");

        Assert.Equal(HttpStatusCode.Unauthorized, (await oldSession.GetAsync("/api/auth/me")).StatusCode);
        // and the new password works
        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(NewClient(), email, "a-brand-new-password")).StatusCode);
    }

    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<string?> HouseholdNameAsync(HttpClient client)
    {
        using var body = JsonDocument.Parse(await client.GetStringAsync("/api/auth/me"));
        return body.RootElement.GetProperty("householdName").GetString();
    }

    // Registers an approved address and returns it. The email is NOT confirmed yet.
    private async Task<string> RegisterApprovedAsync(string householdName = "Home")
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var response = await NewClient().PostAsJsonAsync(
            "/api/auth/register", new { email, password = Password, householdName });
        response.EnsureSuccessStatusCode();
        return email;
    }

    // Registers, then clicks the link from the email, like a real user.
    private async Task<string> CreateConfirmedAccountAsync(string householdName)
    {
        var email = await RegisterApprovedAsync(householdName);
        var body = _factory.Emails.Sent.Last(m => m.To == email).TextBody;
        var link = new Uri(Regex.Match(body, @"https?://\S+").Value).PathAndQuery;
        var confirm = await NewClient().GetAsync(link);
        Assert.Equal("/login?emailConfirmed=1", confirm.Headers.Location?.ToString());
        return email;
    }

    // Asks for a reset email, takes the link from it and sets the new password.
    private async Task ResetPasswordAsync(string email, string newPassword)
    {
        (await NewClient().PostAsJsonAsync("/api/auth/forgot-password", new { email })).EnsureSuccessStatusCode();
        var body = _factory.Emails.Sent.Last(m => m.To == email && m.Subject == "איפוס סיסמה").TextBody;
        var query = System.Web.HttpUtility.ParseQueryString(new Uri(Regex.Match(body, @"https?://\S+").Value).Query);
        var response = await NewClient().PostAsJsonAsync(
            "/api/auth/reset-password", new { userId = query["userId"], token = query["token"], newPassword });
        response.EnsureSuccessStatusCode();
    }
}
