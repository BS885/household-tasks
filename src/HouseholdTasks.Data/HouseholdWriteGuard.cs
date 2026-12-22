using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace HouseholdTasks.Data;

/// <summary>Thrown when code tries to save a change that is outside the signed-in user's household.</summary>
public class HouseholdBoundaryException(string message) : InvalidOperationException(message);

/// <summary>
/// The write-side twin of the query filters. The filters hide other households when reading;
/// this refuses to save a change that touches another household. It is a second line of defense:
/// the code should already take the household from the cookie, and this catches a mistake.
/// </summary>
internal static class HouseholdWriteGuard
{
    public static void Check(ChangeTracker changeTracker, int? currentHouseholdId)
    {
        // No household means no signed-in user: system code such as sign-up or seeding.
        // (Reads in that state return nothing, see the query filters.)
        if (currentHouseholdId is not { } current)
        {
            return;
        }

        foreach (var entry in changeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            switch (entry.Entity)
            {
                case Household household:
                    // A signed-in user never creates a household, and changes only her own.
                    if (entry.State == EntityState.Added || household.Id != current)
                    {
                        throw Blocked(entry);
                    }

                    break;

                case IHouseholdOwned owned:
                    if (owned.HouseholdId != current)
                    {
                        throw Blocked(entry);
                    }

                    // A row cannot be moved INTO the current household from another one either.
                    if (entry.State == EntityState.Modified
                        && entry.OriginalValues.GetValue<int>(nameof(IHouseholdOwned.HouseholdId)) != current)
                    {
                        throw Blocked(entry);
                    }

                    break;
            }
        }
    }

    private static HouseholdBoundaryException Blocked(EntityEntry entry) =>
        new($"Blocked a {entry.State} of {entry.Metadata.ClrType.Name} outside the current household.");
}
