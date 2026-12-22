using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Data.Auth;

public class AccountCreator(UserManager<AppUser> userManager, AppDbContext db) : IAccountCreator
{
    public async Task<IReadOnlyList<string>> ValidatePasswordAsync(string password)
    {
        var errors = new List<string>();

        // Uses the same password rules that were set in AddAuth, so they live in one place.
        // The validators want a user object, but the password rules do not depend on who it is.
        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, new AppUser(), password);
            errors.AddRange(result.Errors.Select(e => e.Code));
        }

        return errors;
    }

    public async Task<AccountCreationResult> CreateAsync(string normalizedEmail, string password, string householdName)
    {
        // Creating an account is system code: it makes a NEW household. If the person doing it
        // happens to be signed in already (with her own cookie), the household write guard must not
        // block it. That would also answer an approved email differently from a not approved one.
        using var guardOff = db.DisableHouseholdWriteGuard();

        // Everything below happens together or not at all. If anything throws before CommitAsync,
        // disposing the transaction rolls it back, so we never keep a user without a household.
        await using var transaction = await db.Database.BeginTransactionAsync();

        var user = new AppUser { UserName = normalizedEmail, Email = normalizedEmail };
        var created = await userManager.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            if (created.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
            {
                return new AccountCreationResult(AccountCreationStatus.AlreadyRegistered, null);
            }

            // The password was already checked, so this is not a normal "wrong input" case.
            throw new InvalidOperationException(
                "Creating the user failed: " + string.Join(", ", created.Errors.Select(e => e.Code)));
        }

        // City stays empty until the city list and settings screen exist (steps 2.7 and 3).
        db.UserProfiles.Add(new UserProfile
        {
            Household = new Household { Name = householdName, City = "", CreatedAt = DateTime.UtcNow },
            Email = normalizedEmail,
            IdentityUserId = user.Id,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        await transaction.CommitAsync();
        return new AccountCreationResult(AccountCreationStatus.Created, user.Id);
    }
}
