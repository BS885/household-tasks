using HouseholdTasks.Core.Settings;

namespace HouseholdTasks.Service.Settings;

/// <summary>Reads the household settings, and saves them after checking the rules (spec 3).</summary>
public class SettingsService(ISettingsStore store)
{
    public const int MaxNameLength = 100;
    public const int MaxCityLength = 100;

    public Task<HouseholdSettings?> GetAsync(CancellationToken cancellationToken = default) =>
        store.GetAsync(cancellationToken);

    /// <summary>
    /// Checks every rule and collects all the errors, so the screen can show them together.
    /// Nothing is saved when there is any error.
    /// </summary>
    public async Task<SettingsSaveResult> SaveAsync(
        HouseholdSettings settings, CancellationToken cancellationToken = default)
    {
        var name = (settings.Name ?? "").Trim();
        var city = (settings.City ?? "").Trim();
        var windows = settings.TimeWindows ?? [];

        var errors = new List<string>();

        if (name.Length == 0)
        {
            errors.Add("HouseholdNameRequired");
        }
        else if (name.Length > MaxNameLength)
        {
            errors.Add("HouseholdNameTooLong");
        }

        // The city may be empty for now: the closed list of cities comes in step 3.
        if (city.Length > MaxCityLength)
        {
            errors.Add("CityTooLong");
        }

        if (windows.GroupBy(window => window.Type).Any(group => group.Count() > 1))
        {
            errors.Add("WindowDuplicated");
        }

        foreach (var window in windows)
        {
            errors.AddRange(CheckWindow(window));
        }

        if (errors.Count > 0)
        {
            return new SettingsSaveResult(errors.Distinct().ToList());
        }

        var cleaned = new HouseholdSettings(name, city, windows);
        var saved = await store.SaveAsync(cleaned, cancellationToken);
        return saved
            ? new SettingsSaveResult([])
            : new SettingsSaveResult(["HouseholdNotFound"]);
    }

    private static IEnumerable<string> CheckWindow(TimeWindowSetting window)
    {
        if (!Enum.IsDefined(window.Type))
        {
            yield return "WindowTypeInvalid";
            yield break;
        }

        // Saturday night starts when Shabbat ends, so the user may only set its end time.
        if (window.Type == TimeWindowType.SaturdayNight)
        {
            if (window.StartTime is not null)
            {
                yield return "SaturdayNightStartNotAllowed";
            }

            yield break;
        }

        // A window that was never set (both times empty) is allowed.
        if (window.StartTime is null && window.EndTime is null)
        {
            yield break;
        }

        if (window.StartTime is null)
        {
            yield return "WindowStartRequired";
        }
        else if (window.EndTime is null)
        {
            yield return "WindowEndRequired";
        }
        else if (window.StartTime >= window.EndTime)
        {
            // This also rejects a window that crosses midnight, such as 22:00 to 01:00.
            yield return "WindowStartMustBeBeforeEnd";
        }
    }
}
