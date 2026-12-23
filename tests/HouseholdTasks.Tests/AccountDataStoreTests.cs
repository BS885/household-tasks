using System.Text.Json;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HouseholdTasks.Tests;

// Account export and deletion on a real Postgres and the real Identity. There is no HTTP request here,
// so the "current household" (normally read from the sign-in cookie) is set by the test itself.
[Collection("Postgres")]
public class AccountDataStoreTests : IDisposable
{
    private const string Password = "correct-horse-battery";

    private readonly PostgresFixture _postgres;
    private readonly SettableHousehold _current = new();
    private readonly RegistrationWebApplicationFactory _baseFactory;
    private readonly Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _factory;

    public AccountDataStoreTests(PostgresFixture postgres)
    {
        _postgres = postgres;
        _baseFactory = new RegistrationWebApplicationFactory(postgres.ConnectionString);
        _factory = _baseFactory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICurrentHousehold>();
            services.AddSingleton<ICurrentHousehold>(_current);
        }));
    }

    public void Dispose()
    {
        _factory.Dispose();
        _baseFactory.Dispose();
    }

    private sealed class SettableHousehold : ICurrentHousehold
    {
        public int? HouseholdId { get; set; }
    }

    private sealed record Account(string UserId, string Email, int HouseholdId, string GoogleSubject);

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    // An account made like a sign-up with a password; with a Google link on top when asked. It also gets
    // two time windows, so there is something hanging from the household. Made with no current household,
    // like the real sign-up.
    private async Task<Account> CreateAccountAsync(bool withGoogle = false, bool passwordAccount = true)
    {
        _current.HouseholdId = null;
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        using var scope = _factory.Services.CreateScope();
        string userId;

        if (passwordAccount)
        {
            var created = await scope.ServiceProvider.GetRequiredService<IAccountCreator>()
                .CreateAsync(email, Password, "Password house");
            userId = created.UserId!;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByIdAsync(userId))!;
            user.EmailConfirmed = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);

            if (withGoogle)
            {
                await scope.ServiceProvider.GetRequiredService<IExternalAccountStore>()
                    .LinkAsync(userId, ExternalLoginProviders.Google, subject);
            }
        }
        else
        {
            userId = (await scope.ServiceProvider.GetRequiredService<IExternalAccountStore>()
                .CreateAsync(email, ExternalLoginProviders.Google, subject, "Google house"))!;
        }

        await using var db = _postgres.CreateDbContext(new NoCurrentHousehold());
        var householdId = (await db.UserProfiles.IgnoreQueryFilters().SingleAsync(p => p.IdentityUserId == userId)).HouseholdId;
        db.TimeWindows.Add(new TimeWindow { HouseholdId = householdId, Type = TimeWindowType.Main, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(19, 0) });
        db.TimeWindows.Add(new TimeWindow { HouseholdId = householdId, Type = TimeWindowType.SaturdayNight, EndTime = new TimeOnly(23, 0) });
        await db.SaveChangesAsync();

        return new Account(userId, email, householdId, subject);
    }

    // Runs one store call as if this household were signed in, in a fresh scope like a fresh request.
    private async Task<T> AsAsync<T>(int? householdId, Func<IAccountDataStore, Task<T>> action)
    {
        _current.HouseholdId = householdId;
        using var scope = _factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<IAccountDataStore>());
    }

    // What is left in the database for this account, looked at from outside (no household filter).
    private async Task<(bool User, int Logins, bool Profile, bool Household, int Windows)> RowsAsync(Account a)
    {
        await using var db = _postgres.CreateDbContext(new NoCurrentHousehold());
        return (
            await db.Users.AnyAsync(u => u.Id == a.UserId),
            await db.UserLogins.CountAsync(l => l.UserId == a.UserId),
            await db.UserProfiles.IgnoreQueryFilters().AnyAsync(p => p.IdentityUserId == a.UserId),
            await db.Households.IgnoreQueryFilters().AnyAsync(h => h.Id == a.HouseholdId),
            await db.TimeWindows.IgnoreQueryFilters().CountAsync(t => t.HouseholdId == a.HouseholdId));
    }

    [Fact]
    public async Task Summary_tells_if_the_account_has_a_password()
    {
        var withPassword = await CreateAccountAsync();
        var googleOnly = await CreateAccountAsync(passwordAccount: false);

        var first = await AsAsync(withPassword.HouseholdId, s => s.GetSummaryAsync(withPassword.UserId));
        var second = await AsAsync(googleOnly.HouseholdId, s => s.GetSummaryAsync(googleOnly.UserId));

        Assert.Equal(new AccountSummary(withPassword.Email, true), first);
        Assert.Equal(new AccountSummary(googleOnly.Email, false), second);
    }

    [Fact]
    public async Task Nothing_is_returned_without_a_household_or_for_a_user_of_another_household()
    {
        var a = await CreateAccountAsync();
        var b = await CreateAccountAsync();

        Assert.Null(await AsAsync(null, s => s.GetSummaryAsync(a.UserId)));
        Assert.Null(await AsAsync(null, s => s.GetExportAsync(a.UserId)));
        Assert.Null(await AsAsync(b.HouseholdId, s => s.GetSummaryAsync(a.UserId)));
        Assert.Null(await AsAsync(b.HouseholdId, s => s.GetExportAsync(a.UserId)));
        Assert.False(await AsAsync(b.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, Password)));
    }

    [Fact]
    public async Task Export_has_the_account_the_household_and_all_four_windows()
    {
        var a = await CreateAccountAsync(withGoogle: true);

        var export = await AsAsync(a.HouseholdId, s => s.GetExportAsync(a.UserId));

        Assert.NotNull(export);
        Assert.Equal(a.Email, export.Account.Email);
        Assert.Equal(["Password", "Google"], export.Account.SignInMethods);
        Assert.Equal("Password house", export.Household.Name);
        Assert.Equal(4, export.TimeWindows.Count);
        Assert.Equal(new TimeOnly(16, 0), export.TimeWindows.Single(w => w.Type == TimeWindowType.Main).StartTime);
        Assert.Null(export.TimeWindows.Single(w => w.Type == TimeWindowType.Evening).EndTime); // never set
    }

    [Fact]
    public async Task Export_never_contains_a_password_hash_or_the_google_id_and_nothing_of_another_household()
    {
        var a = await CreateAccountAsync(withGoogle: true);
        var b = await CreateAccountAsync();
        string hash;
        await using (var db = _postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            hash = (await db.Users.SingleAsync(u => u.Id == a.UserId)).PasswordHash!;
        }

        var export = await AsAsync(a.HouseholdId, s => s.GetExportAsync(a.UserId));

        var json = JsonSerializer.Serialize(export);
        Assert.DoesNotContain(hash, json);
        Assert.DoesNotContain(a.GoogleSubject, json);
        Assert.DoesNotContain(Password, json);
        Assert.DoesNotContain(b.Email, json);
    }

    [Fact]
    public async Task Right_password_is_accepted_and_a_wrong_one_is_not()
    {
        var a = await CreateAccountAsync();

        Assert.True(await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, Password)));
        Assert.False(await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, "wrong-password-123")));
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_and_then_even_the_right_one_is_refused()
    {
        var a = await CreateAccountAsync();

        for (var i = 0; i < 5; i++)
        {
            await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, "wrong-password-123"));
        }

        Assert.False(await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, Password)));
    }

    [Fact]
    public async Task A_right_password_resets_the_count_of_wrong_ones()
    {
        var a = await CreateAccountAsync();

        for (var i = 0; i < 4; i++)
        {
            await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, "wrong-password-123"));
        }

        Assert.True(await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, Password)));
        // 4 wrong again would lock it if the count had not been reset. It does not.
        for (var i = 0; i < 4; i++)
        {
            await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, "wrong-password-123"));
        }

        Assert.True(await AsAsync(a.HouseholdId, s => s.VerifyPasswordAsync(a.UserId, Password)));
    }

    [Fact]
    public async Task Delete_removes_the_user_its_google_links_the_household_and_the_windows_and_nothing_else()
    {
        var a = await CreateAccountAsync(withGoogle: true);
        var b = await CreateAccountAsync(withGoogle: true);
        Assert.Equal((true, 1, true, true, 2), await RowsAsync(a));

        var deleted = await AsAsync(a.HouseholdId, s => s.DeleteAsync(a.UserId));

        Assert.True(deleted);
        Assert.Equal((false, 0, false, false, 0), await RowsAsync(a));
        Assert.Equal((true, 1, true, true, 2), await RowsAsync(b)); // the other household is untouched
    }

    [Fact]
    public async Task Delete_of_a_google_only_account_works_too()
    {
        var a = await CreateAccountAsync(passwordAccount: false);

        Assert.True(await AsAsync(a.HouseholdId, s => s.DeleteAsync(a.UserId)));

        Assert.Equal((false, 0, false, false, 0), await RowsAsync(a));
    }

    [Fact]
    public async Task Delete_keeps_the_email_on_the_approved_list_and_the_address_can_sign_up_again()
    {
        var a = await CreateAccountAsync();
        await using (var db = _postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = a.Email, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        await AsAsync(a.HouseholdId, s => s.DeleteAsync(a.UserId));

        await using (var db = _postgres.CreateDbContext(new NoCurrentHousehold()))
        {
            Assert.True(await db.AllowedEmails.AnyAsync(e => e.Email == a.Email));
        }

        _current.HouseholdId = null;
        using var scope = _factory.Services.CreateScope();
        var again = await scope.ServiceProvider.GetRequiredService<IAccountCreator>().CreateAsync(a.Email, Password, "Again");
        Assert.Equal(AccountCreationStatus.Created, again.Status);
    }

    [Fact]
    public async Task Delete_does_nothing_for_a_user_of_another_household_or_with_no_household()
    {
        var a = await CreateAccountAsync();
        var b = await CreateAccountAsync();

        Assert.False(await AsAsync(b.HouseholdId, s => s.DeleteAsync(a.UserId)));
        Assert.False(await AsAsync(null, s => s.DeleteAsync(a.UserId)));

        Assert.Equal((true, 0, true, true, 2), await RowsAsync(a));
        Assert.Equal((true, 0, true, true, 2), await RowsAsync(b));
    }

    // A guard for the future: every table that has a household_id must be deleted together with the
    // household (ON DELETE CASCADE). Otherwise "delete my account" would leave data behind (spec 12).
    [Fact]
    public async Task Every_table_with_a_household_id_is_deleted_with_the_household()
    {
        await using var db = _postgres.CreateDbContext(new NoCurrentHousehold());

        var tablesThatWouldStayBehind = await db.Database.SqlQueryRaw<string>("""
            SELECT c.table_name AS "Value"
            FROM information_schema.columns c
            WHERE c.table_schema = 'public' AND c.column_name = 'household_id'
              AND NOT EXISTS (
                SELECT 1
                FROM information_schema.referential_constraints rc
                JOIN information_schema.key_column_usage kcu
                  ON kcu.constraint_name = rc.constraint_name AND kcu.constraint_schema = rc.constraint_schema
                WHERE kcu.table_name = c.table_name AND kcu.column_name = 'household_id'
                  AND rc.delete_rule = 'CASCADE')
            """).ToListAsync();

        Assert.Empty(tablesThatWouldStayBehind);
    }
}
