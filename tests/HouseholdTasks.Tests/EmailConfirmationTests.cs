using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// Email confirmation through real HTTP requests: the link from the email, and sending it again.
[Collection("Postgres")]
public class EmailConfirmationTests(PostgresFixture postgres) : IDisposable
{
    private const string GoodPassword = "correct-horse-battery";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Clicking_the_link_confirms_the_email_and_redirects_to_login()
    {
        var email = await RegisterApprovedAsync();

        var response = await ClickAsync(LastLinkTo(email));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login?emailConfirmed=1", response.Headers.Location?.ToString());
        Assert.True(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task Clicking_the_link_does_not_sign_the_user_in()
    {
        var email = await RegisterApprovedAsync();

        var response = await ClickAsync(LastLinkTo(email));

        Assert.False(response.Headers.Contains("Set-Cookie")); // no cookie: the user must log in
    }

    [Fact]
    public async Task Clicking_the_link_twice_is_fine()
    {
        var email = await RegisterApprovedAsync();
        var link = LastLinkTo(email);

        await ClickAsync(link);
        var second = await ClickAsync(link);

        Assert.Equal("/login?emailConfirmed=1", second.Headers.Location?.ToString());
    }

    [Fact]
    public async Task A_wrong_token_does_not_confirm()
    {
        var email = await RegisterApprovedAsync();
        var link = LastLinkTo(email);
        var brokenLink = Regex.Replace(link, "token=[^&]+", "token=not-a-real-token");

        var response = await ClickAsync(brokenLink);

        Assert.Equal("/login?emailConfirmed=0", response.Headers.Location?.ToString());
        Assert.False(await IsConfirmedAsync(email));
    }

    [Fact]
    public async Task A_token_of_another_user_does_not_confirm()
    {
        var first = await RegisterApprovedAsync();
        var second = await RegisterApprovedAsync();
        var tokenOfFirst = Regex.Match(LastLinkTo(first), "token=([^&]+)").Groups[1].Value;
        var userIdOfSecond = Regex.Match(LastLinkTo(second), "userId=([^&]+)").Groups[1].Value;

        var response = await ClickAsync($"/api/auth/confirm-email?userId={userIdOfSecond}&token={tokenOfFirst}");

        Assert.Equal("/login?emailConfirmed=0", response.Headers.Location?.ToString());
        Assert.False(await IsConfirmedAsync(second));
    }

    [Theory]
    [InlineData("/api/auth/confirm-email")]
    [InlineData("/api/auth/confirm-email?userId=abc")]
    [InlineData("/api/auth/confirm-email?token=abc")]
    [InlineData("/api/auth/confirm-email?userId=no-such-user&token=abc")]
    public async Task Missing_or_unknown_parts_redirect_to_login_with_failure(string url)
    {
        var response = await ClickAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/login?emailConfirmed=0", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Resend_sends_a_new_email_to_an_unconfirmed_account()
    {
        var email = await RegisterApprovedAsync();

        var response = await ResendAsync(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, _factory.Emails.Sent.Count(m => m.To == email));
        // The new link works.
        var confirm = await ClickAsync(LastLinkTo(email));
        Assert.Equal("/login?emailConfirmed=1", confirm.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Resend_sends_nothing_to_a_confirmed_or_unknown_address_and_answers_the_same()
    {
        var confirmed = await RegisterApprovedAsync();
        await ClickAsync(LastLinkTo(confirmed));
        var sentBefore = _factory.Emails.Sent.Count;

        var forConfirmed = await ResendAsync(confirmed);
        var forUnknown = await ResendAsync($"nobody-{Guid.NewGuid():N}@example.com");
        var forUnconfirmed = await ResendAsync(await RegisterApprovedAsync());

        Assert.Equal(sentBefore + 1 + 1, _factory.Emails.Sent.Count); // +1 registration, +1 resend (unconfirmed)
        var body = await forUnconfirmed.Content.ReadAsStringAsync();
        Assert.Equal(body, await forConfirmed.Content.ReadAsStringAsync());
        Assert.Equal(body, await forUnknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Resend_with_a_malformed_email_is_rejected()
    {
        var response = await ResendAsync("not-an-email");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // A client that does not follow redirects, so the tests can read where the server sends us.
    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private Task<HttpResponseMessage> ClickAsync(string pathAndQuery) => NewClient().GetAsync(pathAndQuery);

    private Task<HttpResponseMessage> ResendAsync(string email) =>
        NewClient().PostAsJsonAsync("/api/auth/resend-confirmation", new { email });

    // Registers a new approved address and returns it.
    private async Task<string> RegisterApprovedAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var response = await NewClient().PostAsJsonAsync(
            "/api/auth/register", new { email, password = GoodPassword, householdName = "Home" });
        response.EnsureSuccessStatusCode();
        return email;
    }

    // The path and query of the newest link that was emailed to this address.
    private string LastLinkTo(string email)
    {
        var body = _factory.Emails.Sent.Last(m => m.To == email).TextBody;
        return new Uri(Regex.Match(body, @"https?://\S+").Value).PathAndQuery;
    }

    private async Task<bool> IsConfirmedAsync(string email)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        return (await db.Users.SingleAsync(u => u.Email == email)).EmailConfirmed;
    }
}
