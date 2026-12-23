using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Data.Auth;

public class ExternalAccountStore(UserManager<AppUser> userManager, AppDbContext db) : IExternalAccountStore
{
    public async Task<string?> FindUserIdByLoginAsync(string provider, string providerKey) =>
        (await userManager.FindByLoginAsync(provider, providerKey))?.Id;

    public async Task<string?> FindUserIdByEmailAsync(string normalizedEmail) =>
        (await userManager.FindByEmailAsync(normalizedEmail))?.Id;

    public async Task LinkAsync(string userId, string provider, string providerKey)
    {
        var user = await userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException("The user to link was not found.");

        // Someone could have registered this approved email with a password of their own and never
        // confirmed it. The real owner now proves the email through Google. If we kept that password,
        // the person who set it could still sign in. So an unconfirmed account loses its password.
        if (!user.EmailConfirmed)
        {
            Check(await userManager.RemovePasswordAsync(user));
            user.EmailConfirmed = true;
            Check(await userManager.UpdateAsync(user));
        }

        Check(await userManager.AddLoginAsync(user, new UserLoginInfo(provider, providerKey, provider)));
    }

    public async Task<string?> CreateAsync(string normalizedEmail, string provider, string providerKey, string householdName)
    {
        // Same reasoning as AccountCreator: this makes a NEW household, so the write guard is off.
        using var guardOff = db.DisableHouseholdWriteGuard();

        // The user, the login link, the household and the profile are saved together or not at all.
        await using var transaction = await db.Database.BeginTransactionAsync();

        // No password: this person signs in with Google. Google already checked the email.
        var user = new AppUser { UserName = normalizedEmail, Email = normalizedEmail, EmailConfirmed = true };
        var created = await userManager.CreateAsync(user);
        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return null;
            }

            throw new InvalidOperationException(
                "Creating the user failed: " + string.Join(", ", created.Errors.Select(e => e.Code)));
        }

        Check(await userManager.AddLoginAsync(user, new UserLoginInfo(provider, providerKey, provider)));

        db.UserProfiles.Add(new UserProfile
        {
            Household = new Household { Name = householdName, City = "", CreatedAt = DateTime.UtcNow },
            Email = normalizedEmail,
            IdentityUserId = user.Id,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        await transaction.CommitAsync();
        return user.Id;
    }

    // Identity reports failures as a result object. Here a failure is unexpected, so we throw
    // (the central handler turns it into a generic 500 and never shows the details).
    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Identity operation failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }
    }
}
