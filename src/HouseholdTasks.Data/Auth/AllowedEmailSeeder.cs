using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data.Auth;

/// <summary>
/// Puts the first approved email addresses into the allowed_emails table.
/// Safe to run on every start: addresses that already exist are skipped.
/// </summary>
public static class AllowedEmailSeeder
{
    /// <param name="commaSeparatedEmails">For example "a@x.com,b@y.com". Null or empty adds nothing.</param>
    /// <returns>How many addresses were newly added.</returns>
    public static async Task<int> SeedAsync(
        AppDbContext db, string? commaSeparatedEmails, CancellationToken cancellationToken = default)
    {
        var wanted = (commaSeparatedEmails ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(EmailNormalizer.Normalize)
            .Where(email => email.Length > 0)
            .Distinct()
            .ToList();

        if (wanted.Count == 0)
        {
            return 0;
        }

        var existing = await db.AllowedEmails
            .Where(e => wanted.Contains(e.Email))
            .Select(e => e.Email)
            .ToListAsync(cancellationToken);

        var toAdd = wanted.Except(existing).ToList();
        foreach (var email in toAdd)
        {
            db.AllowedEmails.Add(new AllowedEmail { Email = email, CreatedAt = DateTime.UtcNow });
        }

        await db.SaveChangesAsync(cancellationToken);
        return toAdd.Count;
    }
}
