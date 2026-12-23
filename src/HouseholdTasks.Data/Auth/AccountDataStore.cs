using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data.Auth;

// Reads, exports and deletes the account of the signed-in user and her household.
// No household id is used on purpose: the query filters in AppDbContext limit every query to the
// current household (the one in the sign-in cookie). With no household they return nothing, so the
// answers below are null or false. A user id that is not in the current household finds no profile.
public class AccountDataStore(UserManager<AppUser> userManager, AppDbContext db) : IAccountDataStore
{
    public async Task<AccountSummary?> GetSummaryAsync(string userId, CancellationToken cancellationToken = default)
    {
        var profile = await FindProfileAsync(userId, cancellationToken);
        var user = profile is null ? null : await userManager.FindByIdAsync(userId);
        return user is null ? null : new AccountSummary(profile!.Email, await userManager.HasPasswordAsync(user));
    }

    public async Task<AccountExport?> GetExportAsync(string userId, CancellationToken cancellationToken = default)
    {
        var profile = await FindProfileAsync(userId, cancellationToken);
        var user = profile is null ? null : await userManager.FindByIdAsync(userId);
        if (profile is null || user is null)
        {
            return null;
        }

        var household = await db.Households.AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (household is null)
        {
            return null;
        }

        // Only the NAMES of the sign-in methods. Never the password hash or the Google id.
        var methods = new List<string>();
        if (await userManager.HasPasswordAsync(user))
        {
            methods.Add("Password");
        }

        methods.AddRange((await userManager.GetLoginsAsync(user)).Select(l => l.LoginProvider));

        var rows = await db.TimeWindows.AsNoTracking().ToListAsync(cancellationToken);

        // Always four windows, in the order of the enum, like the settings screen. A window that was
        // never set has empty times.
        var windows = Enum.GetValues<TimeWindowType>()
            .Select(type =>
            {
                var row = rows.FirstOrDefault(r => r.Type == type);
                return new TimeWindowSetting(type, row?.StartTime, row?.EndTime);
            })
            .ToList();

        return new AccountExport(
            DateTime.UtcNow,
            new ExportedAccount(profile.Email, profile.CreatedAt, methods),
            new ExportedHousehold(household.Name, household.City, household.CreatedAt),
            windows);
    }

    public async Task<bool> VerifyPasswordAsync(string userId, string password)
    {
        // The user must belong to the current household, like everything else here.
        if (await FindProfileAsync(userId, CancellationToken.None) is null)
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return false;
        }

        if (await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.ResetAccessFailedCountAsync(user);
            return true;
        }

        // Same as a wrong password at sign-in: 5 in a row lock the account for 15 minutes.
        await userManager.AccessFailedAsync(user);
        return false;
    }

    public async Task<bool> DeleteAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (await FindProfileAsync(userId, cancellationToken) is null)
        {
            return false;
        }

        // The household and the user are deleted together, or not at all: disposing the transaction
        // without committing rolls everything back.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // The query filter limits this to the current household. The database deletes everything that
        // hangs from it (the profile, the time windows and, later, tasks and laundry) by cascade.
        // A new table with a household_id must cascade too, or it would stay behind.
        var deletedHouseholds = await db.Households.ExecuteDeleteAsync(cancellationToken);
        if (deletedHouseholds != 1)
        {
            return false;
        }

        // Deleting the Identity user also deletes its Google links, claims and tokens by cascade.
        // The approved email list is not touched, so the address can sign up again.
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return false;
        }

        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Deleting the user failed: " + string.Join(", ", result.Errors.Select(e => e.Code)));
        }

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    // AsNoTracking on purpose: the database deletes the profile by cascade, and a tracked copy would
    // make EF try to delete it a second time.
    private Task<UserProfile?> FindProfileAsync(string userId, CancellationToken cancellationToken) =>
        db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(p => p.IdentityUserId == userId, cancellationToken);
}
