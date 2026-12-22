using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Web;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// Temporary lock of an account after 5 wrong passwords in a row (15 minutes).
[Collection("Postgres")]
public class LockoutTests(PostgresFixture postgres) : IDisposable
{
    private const string Password = "correct-horse-battery";
    private const string WrongPassword = "definitely-wrong-123";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task After_five_wrong_passwords_even_the_right_password_is_refused_with_the_same_answer()
    {
        var email = await CreateConfirmedAccountAsync();
        HttpResponseMessage lastWrong = null!;
        for (var i = 0; i < 5; i++)
        {
            lastWrong = await LoginAsync(email, WrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, lastWrong.StatusCode);
        }

        var rightButLocked = await LoginAsync(email, Password);

        Assert.Equal(HttpStatusCode.Unauthorized, rightButLocked.StatusCode);
        Assert.False(rightButLocked.Headers.Contains("Set-Cookie"));
        // Nothing in the answer shows that the account is locked.
        Assert.Equal(await lastWrong.Content.ReadAsStringAsync(), await rightButLocked.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Four_wrong_passwords_do_not_lock()
    {
        var email = await CreateConfirmedAccountAsync();
        for (var i = 0; i < 4; i++)
        {
            await LoginAsync(email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(email, Password)).StatusCode);
    }

    [Fact]
    public async Task A_successful_sign_in_resets_the_count()
    {
        var email = await CreateConfirmedAccountAsync();

        // 4 wrong + success, twice. Without the reset, the 5th wrong password overall would lock.
        for (var round = 0; round < 2; round++)
        {
            for (var i = 0; i < 4; i++)
            {
                await LoginAsync(email, WrongPassword);
            }

            Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(email, Password)).StatusCode);
        }
    }

    [Fact]
    public async Task The_lock_lasts_about_fifteen_minutes()
    {
        var email = await CreateConfirmedAccountAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(email, WrongPassword);
        }

        var lockEnd = (await FindUserAsync(email)).LockoutEnd;

        Assert.NotNull(lockEnd);
        var remaining = lockEnd.Value - DateTimeOffset.UtcNow;
        Assert.InRange(remaining, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task When_the_lock_time_has_passed_the_right_password_works_again()
    {
        var email = await CreateConfirmedAccountAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, Password)).StatusCode);

        // Instead of waiting 15 minutes: move the end of the lock into the past.
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(email, Password)).StatusCode);
    }

    [Fact]
    public async Task The_lock_is_per_account()
    {
        var locked = await CreateConfirmedAccountAsync();
        var other = await CreateConfirmedAccountAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(locked, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(other, Password)).StatusCode);
    }

    [Fact]
    public async Task Resetting_the_password_unlocks_the_account()
    {
        var email = await CreateConfirmedAccountAsync();
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(email, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(email, Password)).StatusCode); // locked

        await ResetPasswordAsync(email, "a-brand-new-password");

        Assert.Equal(HttpStatusCode.NoContent, (await LoginAsync(email, "a-brand-new-password")).StatusCode);
        Assert.Equal(0, (await FindUserAsync(email)).AccessFailedCount);
    }

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    private async Task<AppUser> FindUserAsync(string email)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        return await db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
    }

    // Registers an approved address and clicks the link from the email, like a real user.
    private async Task<string> CreateConfirmedAccountAsync()
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        await using (var db = postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        (await client.PostAsJsonAsync(
            "/api/auth/register", new { email, password = Password, householdName = "Home" })).EnsureSuccessStatusCode();
        var body = _factory.Emails.Sent.Last(m => m.To == email).TextBody;
        var link = new Uri(Regex.Match(body, @"https?://\S+").Value).PathAndQuery;
        var confirm = await client.GetAsync(link);
        Assert.Equal("/login?emailConfirmed=1", confirm.Headers.Location?.ToString());
        return email;
    }

    // Asks for a reset email, takes the link from it and sets the new password.
    private async Task ResetPasswordAsync(string email, string newPassword)
    {
        var client = _factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/forgot-password", new { email })).EnsureSuccessStatusCode();
        var body = _factory.Emails.Sent.Last(m => m.To == email && m.Subject == "איפוס סיסמה").TextBody;
        var query = HttpUtility.ParseQueryString(new Uri(Regex.Match(body, @"https?://\S+").Value).Query);
        (await client.PostAsJsonAsync(
            "/api/auth/reset-password", new { userId = query["userId"], token = query["token"], newPassword }))
            .EnsureSuccessStatusCode();
    }
}
