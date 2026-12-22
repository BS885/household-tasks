using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// The web app, started on the real test database (instead of the placeholder one).
public class RegistrationWebApplicationFactory(string connectionString) : TestWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("ConnectionStrings:Default", connectionString);
    }
}

// Sign-up through real HTTP requests, on a real Postgres. Each test uses its own unique
// addresses (the database is shared by all tests), and checks both the answer and the database.
[Collection("Postgres")]
public class RegistrationTests(PostgresFixture postgres) : IDisposable
{
    private const string GoodPassword = "correct-horse-battery";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Approved_email_creates_user_household_and_linked_profile()
    {
        var email = await NewApprovedEmailAsync();

        var response = await RegisterAsync(email, GoodPassword, "The Cohens");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        var user = await db.Users.SingleAsync(u => u.Email == email);
        Assert.False(user.EmailConfirmed); // cannot sign in until the email is confirmed
        var profile = await db.UserProfiles.IgnoreQueryFilters().SingleAsync(p => p.IdentityUserId == user.Id);
        Assert.Equal(email, profile.Email);
        var household = await db.Households.IgnoreQueryFilters().SingleAsync(h => h.Id == profile.HouseholdId);
        Assert.Equal("The Cohens", household.Name);
    }

    [Fact]
    public async Task Email_that_is_not_approved_creates_nothing()
    {
        var email = NewEmail();

        var response = await RegisterAsync(email, GoodPassword, "The Levis");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        Assert.False(await db.UserProfiles.IgnoreQueryFilters().AnyAsync(p => p.Email == email));
    }

    [Fact]
    public async Task Answer_is_identical_for_approved_and_not_approved_emails()
    {
        var approved = await RegisterAsync(await NewApprovedEmailAsync(), GoodPassword, "Home");
        var notApproved = await RegisterAsync(NewEmail(), GoodPassword, "Home");

        Assert.Equal(approved.StatusCode, notApproved.StatusCode);
        Assert.Equal(await approved.Content.ReadAsStringAsync(), await notApproved.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registering_twice_creates_one_account_and_the_same_answer()
    {
        var email = await NewApprovedEmailAsync();

        var first = await RegisterAsync(email, GoodPassword, "Home");
        var second = await RegisterAsync(email, GoodPassword, "Home");

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.Equal(1, await db.Users.CountAsync(u => u.Email == email));
        Assert.Equal(1, await db.UserProfiles.IgnoreQueryFilters().CountAsync(p => p.Email == email));
    }

    [Fact]
    public async Task Capital_letters_and_spaces_do_not_bypass_the_approved_list()
    {
        var email = await NewApprovedEmailAsync();

        var response = await RegisterAsync($"  {email.ToUpperInvariant()}  ", GoodPassword, "Home");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.True(await db.Users.AnyAsync(u => u.Email == email)); // stored normalized
    }

    [Fact]
    public async Task Weak_password_is_rejected_the_same_way_for_everyone()
    {
        var approvedEmail = await NewApprovedEmailAsync();
        var otherEmail = NewEmail();

        var forApproved = await RegisterAsync(approvedEmail, "short", "Home");
        var forOther = await RegisterAsync(otherEmail, "short", "Home");

        Assert.Equal(HttpStatusCode.BadRequest, forApproved.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, forOther.StatusCode);
        Assert.Contains("PasswordTooShort", await PasswordErrorsAsync(forApproved));
        Assert.Equal(await PasswordErrorsAsync(forApproved), await PasswordErrorsAsync(forOther));

        // Nothing was created for the approved email either.
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.False(await db.Users.AnyAsync(u => u.Email == approvedEmail));
    }

    [Theory]
    [InlineData("not-an-email", GoodPassword, "Home", "Email")]
    [InlineData("", GoodPassword, "Home", "Email")]
    [InlineData("a@example.com", "", "Home", "Password")]
    [InlineData("a@example.com", GoodPassword, "", "HouseholdName")]
    [InlineData("a@example.com", GoodPassword, "   ", "HouseholdName")]
    public async Task Malformed_input_is_rejected_with_the_field_name(
        string email, string password, string householdName, string expectedField)
    {
        var response = await RegisterAsync(email, password, householdName);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty(expectedField, out _));
    }

    [Fact]
    public async Task Too_long_password_is_rejected()
    {
        var response = await RegisterAsync(NewEmail(), new string('x', 129), "Home");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task When_creating_the_profile_fails_no_user_is_left_behind_and_no_details_leak()
    {
        // Force a failure AFTER the user was created: another profile already holds this email,
        // and profile emails are unique. So creating the user works, creating the profile fails.
        var email = await NewApprovedEmailAsync();
        await SeedProfileWithEmailAsync(email);

        var response = await RegisterAsync(email, GoodPassword, "Home");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("user_profiles", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("duplicate", body, StringComparison.OrdinalIgnoreCase);

        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.False(await db.Users.AnyAsync(u => u.Email == email)); // rolled back: no orphan user
    }

    private Task<HttpResponseMessage> RegisterAsync(string email, string password, string householdName) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new { email, password, householdName });

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private async Task<string> NewApprovedEmailAsync()
    {
        var email = NewEmail();
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        return email;
    }

    // A profile (with its own user and household) that already uses the given email.
    private async Task SeedProfileWithEmailAsync(string email)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        var otherUser = new AppUser { UserName = $"other-{Guid.NewGuid():N}", Email = $"other-{Guid.NewGuid():N}@example.com" };
        db.Users.Add(otherUser);
        await db.SaveChangesAsync();
        db.UserProfiles.Add(new UserProfile
        {
            Household = new Household { Name = "Other", City = "", CreatedAt = DateTime.UtcNow },
            Email = email,
            IdentityUserId = otherUser.Id,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    // The error codes under the "Password" field, as one comparable text.
    private static async Task<string> PasswordErrorsAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var codes = body.RootElement.GetProperty("errors").GetProperty("Password").EnumerateArray();
        return string.Join(",", codes.Select(c => c.GetString()).Order());
    }
}
