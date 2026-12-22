using HouseholdTasks.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data.Settings;

// Reads and writes the settings of the current household.
// No household id is used here on purpose: the query filters in AppDbContext already limit
// every query to the current household, and with no household they return nothing.
public class SettingsStore(AppDbContext db) : ISettingsStore
{
    public async Task<HouseholdSettings?> GetAsync(CancellationToken cancellationToken = default)
    {
        var household = await db.Households
            .AsNoTracking()
            .Select(h => new { h.Name, h.City })
            .SingleOrDefaultAsync(cancellationToken);
        if (household is null)
        {
            return null;
        }

        var rows = await db.TimeWindows.AsNoTracking().ToListAsync(cancellationToken);

        // Always four windows, in the order of the enum. A type with no row was never set.
        var windows = Enum.GetValues<TimeWindowType>()
            .Select(type =>
            {
                var row = rows.FirstOrDefault(r => r.Type == type);
                return new TimeWindowSetting(type, row?.StartTime, row?.EndTime);
            })
            .ToList();

        return new HouseholdSettings(household.Name, household.City, windows);
    }

    public async Task<bool> SaveAsync(HouseholdSettings settings, CancellationToken cancellationToken = default)
    {
        var household = await db.Households.SingleOrDefaultAsync(cancellationToken);
        if (household is null)
        {
            return false;
        }

        household.Name = settings.Name;
        household.City = settings.City;

        var rows = await db.TimeWindows.ToListAsync(cancellationToken);

        // Only the windows that were sent are touched. A window that was not sent stays as it is.
        foreach (var window in settings.TimeWindows)
        {
            var row = rows.FirstOrDefault(r => r.Type == window.Type);

            // A window with no end time is "not set": the end time is required in the table,
            // so such a window has no row. The service already refuses a start without an end.
            if (window.EndTime is null)
            {
                if (row is not null)
                {
                    db.TimeWindows.Remove(row);
                }

                continue;
            }

            if (row is null)
            {
                db.TimeWindows.Add(new TimeWindow
                {
                    HouseholdId = household.Id,
                    Type = window.Type,
                    StartTime = window.StartTime,
                    EndTime = window.EndTime.Value
                });
            }
            else
            {
                row.StartTime = window.StartTime;
                row.EndTime = window.EndTime.Value;
            }
        }

        // One save: all the changes are written together in one transaction, or none of them.
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
