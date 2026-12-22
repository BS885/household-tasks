using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Tests;

// Password reset through real HTTP requests: asking for the email, and using the link.
[Collection("Postgres")]
public class PasswordResetTests(PostgresFixture postgres) : IDisposable
{
    private const string OldPassword = "correct-horse-battery";
    private const string NewPassword = "another-long-password";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Asking_for_a_reset_sends_one_email_with_a_link_to_the_reset_page()
    {
        var email = await RegisterApprovedAsync();
        _factory.Emails.Clear();

        var response = await ForgotAsync(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var sent = Assert.Single(_factory.Emails.Sent);
        Assert.Equal(email, sent.To);
        Assert.Contains("/reset-password?userId=", sent.TextBody);
        Assert.Contains("&token=", sent.TextBody);
    }

    [Fact]
    public async Task Unknown_address_gets_no_email_and_the_same_answer()
    {
        var known = await RegisterApprovedAsync();
        _factory.Emails.Clear();

        var forKnown = await ForgotAsync(known);
        var forUnknown = await ForgotAsync($"nobody-{Guid.NewGuid():N}@example.com");

        Assert.Equal(HttpStatusCode.OK, forUnknown.StatusCode);
        Assert.Equal(await forKnown.Content.ReadAsStringAsync(), await forUnknown.Content.ReadAsStringAsync());
        Assert.Single(_factory.Emails.Sent); // only the known address got an email
    }

    [Fact]
    public async Task When_the_mail_server_is_down_the_answer_does_not_change()
    {
        var email = await RegisterApprovedAsync();
        var unknown = await ForgotAsync($"nobody-{Guid.NewGuid():N}@example.com");
        _factory.Emails.Fail = true;

        var response = await ForgotAsync(email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(await unknown.Content.ReadAsStringAsync(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Reset_with_the_link_changes_the_password_and_the_security_stamp()
    {
        var email = await RegisterApprovedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);
        var stampBefore = (await FindUserAsync(email)).SecurityStamp;

        var response = await ResetAsync(userId, token, NewPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await FindUserAsync(email);
        Assert.True(await CheckPasswordAsync(user, NewPassword));
        Assert.False(await CheckPasswordAsync(user, OldPassword));
        Assert.NotEqual(stampBefore, user.SecurityStamp); // old sign-ins stop being valid
    }

    [Fact]
    public async Task Reset_also_confirms_the_email()
    {
        var email = await RegisterApprovedAsync();
        Assert.False((await FindUserAsync(email)).EmailConfirmed);
        var (userId, token) = await RequestResetLinkAsync(email);

        await ResetAsync(userId, token, NewPassword);

        Assert.True((await FindUserAsync(email)).EmailConfirmed);
    }

    [Fact]
    public async Task The_link_works_only_once()
    {
        var email = await RegisterApprovedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);
        await ResetAsync(userId, token, NewPassword);

        var again = await ResetAsync(userId, token, "yet-another-password");

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("InvalidToken", await ErrorCodesAsync(again, "Token"));
        Assert.True(await CheckPasswordAsync(await FindUserAsync(email), NewPassword)); // unchanged
    }

    [Fact]
    public async Task A_wrong_token_is_rejected_and_the_password_stays()
    {
        var email = await RegisterApprovedAsync();
        var (userId, _) = await RequestResetLinkAsync(email);

        var response = await ResetAsync(userId, "not-a-real-token", NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("InvalidToken", await ErrorCodesAsync(response, "Token"));
        Assert.True(await CheckPasswordAsync(await FindUserAsync(email), OldPassword));
    }

    [Fact]
    public async Task A_token_of_another_user_is_rejected()
    {
        var first = await RegisterApprovedAsync();
        var second = await RegisterApprovedAsync();
        var (_, tokenOfFirst) = await RequestResetLinkAsync(first);
        var (userIdOfSecond, _) = await RequestResetLinkAsync(second);

        var response = await ResetAsync(userIdOfSecond, tokenOfFirst, NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await CheckPasswordAsync(await FindUserAsync(second), OldPassword));
    }

    [Fact]
    public async Task A_weak_new_password_is_rejected_and_the_same_link_can_be_used_again()
    {
        var email = await RegisterApprovedAsync();
        var (userId, token) = await RequestResetLinkAsync(email);

        var weak = await ResetAsync(userId, token, "short");

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Contains("PasswordTooShort", await ErrorCodesAsync(weak, "NewPassword"));
        Assert.True(await CheckPasswordAsync(await FindUserAsync(email), OldPassword));

        var retry = await ResetAsync(userId, token, NewPassword);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Theory]
    [InlineData("", "token", NewPassword)]
    [InlineData("user", "", NewPassword)]
    [InlineData("user", "token", "")]
    public async Task Missing_fields_are_rejected(string userId, string token, string newPassword)
    {
        var response = await ResetAsync(userId, token, newPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Asking_for_a_reset_with_a_malformed_email_is_rejected()
    {
        var response = await ForgotAsync("not-an-email");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        _factory.CreateCsrfClient(allowAutoRedirect: true).PostAsJsonAsync("/api/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> ResetAsync(string userId, string token, string newPassword) =>
        _factory.CreateCsrfClient(allowAutoRedirect: true).PostAsJsonAsync("/api/auth/reset-password", new { userId, token, newPassword });

    // Registers a new approved address (password OldPassword) and returns it.
    private async Task<string> RegisterApprovedAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var response = await _factory.CreateCsrfClient(allowAutoRedirect: true).PostAsJsonAsync(
            "/api/auth/register", new { email, password = OldPassword, householdName = "Home" });
        response.EnsureSuccessStatusCode();
        return email;
    }

    // Asks for a reset email and returns the userId and token from the link inside it.
    private async Task<(string UserId, string Token)> RequestResetLinkAsync(string email)
    {
        (await ForgotAsync(email)).EnsureSuccessStatusCode();
        var body = _factory.Emails.Sent.Last(m => m.To == email && m.Subject == "איפוס סיסמה").TextBody;
        var query = HttpUtility.ParseQueryString(new Uri(Regex.Match(body, @"https?://\S+").Value).Query);
        return (query["userId"]!, query["token"]!);
    }

    private async Task<AppUser> FindUserAsync(string email)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        return await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
    }

    private async Task<bool> CheckPasswordAsync(AppUser user, string password)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>().CheckPasswordAsync(user, password);
    }

    // The error codes under one field name of the 400 answer.
    private static async Task<string> ErrorCodesAsync(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var codes = body.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray();
        return string.Join(",", codes.Select(c => c.GetString()).Order());
    }
}
