namespace HouseholdTasks.Core.Settings;

/// <param name="Errors">
/// Empty means the settings were saved. Otherwise error codes, such as "HouseholdNameRequired"
/// or "WindowStartMustBeBeforeEnd". The codes are not texts: React shows the Hebrew message.
/// </param>
public sealed record SettingsSaveResult(IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>
/// Reads and writes the settings of the signed-in household. It takes no household id on
/// purpose: the implementation uses the current household, so one household can never
/// reach the settings of another.
/// </summary>
public interface ISettingsStore
{
    /// <returns>
    /// The settings, with all four time windows (an unset window has empty times),
    /// or null when there is no current household.
    /// </returns>
    Task<HouseholdSettings?> GetAsync(CancellationToken cancellationToken = default);

    /// <returns>True when saved, false when there is no current household (nothing is written).</returns>
    Task<bool> SaveAsync(HouseholdSettings settings, CancellationToken cancellationToken = default);
}
