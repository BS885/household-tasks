using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using HouseholdTasks.Service.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Tests;

// The Google account store and the sign-in rules on a real Postgres and the real Identity,
// without Google itself: the tests give the service the profile that Google would return.
[Collection("Postgres")]
public class ExternalAccountStoreTests(PostgresFixture postgres) : IDisposable
{
    private const string Password = "correct-horse-battery";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    private static string NewEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private async Task AllowAsync(string email)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    // A password account made the way sign-up makes it, but with the email confirmed or not as we choose.
    private async Task<string> CreatePasswordAccountAsync(string email, bool confirmed)
    {
        using var scope = _factory.Services.CreateScope();
        var creator = scope.ServiceProvider.GetRequiredService<IAccountCreator>();
        var created = await creator.CreateAsync(email, Password, "Password house");
        Assert.Equal(AccountCreationStatus.Created, created.Status);

        if (confirmed)
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByIdAsync(created.UserId!))!;
            user.EmailConfirmed = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }

        return created.UserId!;
    }

    private static GoogleProfile Profile(string email, string subject, string name = "Rivka Cohen") =>
        new(subject, email, EmailVerified: true, name);

    [Fact]
    public async Task Create_makes_a_confirmed_user_without_a_password_with_a_google_login_and_a_household()
    {
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IExternalAccountStore>();

        var userId = await store.CreateAsync(email, ExternalLoginProviders.Google, subject, "Google house");

        Assert.NotNull(userId);
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(userId))!;
        Assert.True(user.EmailConfirmed);
        Assert.False(await users.HasPasswordAsync(user));
        Assert.Equal(userId, await store.FindUserIdByLoginAsync(ExternalLoginProviders.Google, subject));
        Assert.Equal(userId, await store.FindUserIdByEmailAsync(email));

        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        var profile = await db.UserProfiles.IgnoreQueryFilters().Include(p => p.Household)
            .SingleAsync(p => p.IdentityUserId == userId);
        Assert.Equal("Google house", profile.Household!.Name);
        Assert.Equal(email, profile.Email);
    }

    [Fact]
    public async Task Create_for_an_email_that_already_has_an_account_returns_null_and_creates_no_household()
    {
        var email = NewEmail();
        await CreatePasswordAccountAsync(email, confirmed: true);
        var houseName = $"House-{Guid.NewGuid():N}";
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IExternalAccountStore>();

        var userId = await store.CreateAsync(email, ExternalLoginProviders.Google, $"g-{Guid.NewGuid():N}", houseName);

        Assert.Null(userId);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.False(await db.Households.IgnoreQueryFilters().AnyAsync(h => h.Name == houseName));
    }

    [Fact]
    public async Task Link_to_a_confirmed_account_adds_google_and_keeps_the_password()
    {
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        var userId = await CreatePasswordAccountAsync(email, confirmed: true);
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IExternalAccountStore>();

        await store.LinkAsync(userId, ExternalLoginProviders.Google, subject);

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(userId))!;
        Assert.True(await users.CheckPasswordAsync(user, Password)); // the owner can still use it
        Assert.Equal(userId, await store.FindUserIdByLoginAsync(ExternalLoginProviders.Google, subject));
    }

    [Fact]
    public async Task Link_to_an_unconfirmed_account_removes_the_password_and_confirms_the_email()
    {
        // Someone registered an approved email and never confirmed it. The real owner now comes with
        // Google. The password that the first person set must stop working.
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        var userId = await CreatePasswordAccountAsync(email, confirmed: false);
        using var scope = _factory.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IExternalAccountStore>();

        await store.LinkAsync(userId, ExternalLoginProviders.Google, subject);

        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = (await users.FindByIdAsync(userId))!;
        Assert.False(await users.HasPasswordAsync(user));
        Assert.False(await users.CheckPasswordAsync(user, Password));
        Assert.True(user.EmailConfirmed);
        Assert.Equal(userId, await store.FindUserIdByLoginAsync(ExternalLoginProviders.Google, subject));
    }

    [Fact]
    public async Task Service_with_the_real_store_creates_the_account_then_recognizes_the_same_google_user()
    {
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        await AllowAsync(email);
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GoogleSignInService>();

        var first = await service.SignInAsync(Profile(email, subject));
        var second = await service.SignInAsync(Profile(email, subject));

        Assert.True(first.Succeeded);
        Assert.Equal(first.UserId, second.UserId); // no second account
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.Equal(1, await db.UserProfiles.IgnoreQueryFilters().CountAsync(p => p.Email == email));
    }

    [Fact]
    public async Task Service_with_the_real_store_links_google_to_an_existing_account_of_the_same_email()
    {
        var email = NewEmail();
        var subject = $"g-{Guid.NewGuid():N}";
        await AllowAsync(email);
        var userId = await CreatePasswordAccountAsync(email, confirmed: true);
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GoogleSignInService>();

        var result = await service.SignInAsync(Profile(email, subject));

        Assert.Equal(userId, result.UserId);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.Equal(1, await db.UserProfiles.IgnoreQueryFilters().CountAsync(p => p.Email == email)); // still one household
    }

    [Fact]
    public async Task Service_with_the_real_store_refuses_an_email_that_is_not_approved_and_creates_nothing()
    {
        var email = NewEmail(); // never added to the approved list
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<GoogleSignInService>();

        var result = await service.SignInAsync(Profile(email, $"g-{Guid.NewGuid():N}"));

        Assert.False(result.Succeeded);
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
    }
}
