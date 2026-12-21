using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data.Auth;

public class AllowedEmailList(AppDbContext db) : IAllowedEmailList
{
    public Task<bool> ContainsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        db.AllowedEmails.AnyAsync(e => e.Email == normalizedEmail, cancellationToken);
}
