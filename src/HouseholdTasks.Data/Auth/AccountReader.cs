using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data.Auth;

public class AccountReader(AppDbContext db) : IAccountReader
{
    // No IgnoreQueryFilters here, on purpose: the household filter must apply. A user whose cookie
    // has no household (or a different one) gets nothing back.
    public Task<AccountInfo?> GetAsync(string identityUserId, CancellationToken cancellationToken = default) =>
        db.UserProfiles
            .Where(p => p.IdentityUserId == identityUserId)
            .Select(p => new AccountInfo(p.Email, p.HouseholdId, p.Household!.Name))
            .FirstOrDefaultAsync(cancellationToken);
}
