using System.ComponentModel.DataAnnotations;
using HouseholdTasks.Core.Settings;

namespace HouseholdTasks.Web.Settings;

/// <summary>
/// The request that saves the household settings. The attributes check only the shape of the input.
/// The rules (name length, time windows and so on) are in SettingsService, so they are not repeated here.
/// Times are written as "HH:mm:ss", and the window type as its name ("Main", "SaturdayNight"...).
/// The household is never part of the request: it comes from the sign-in cookie.
/// </summary>
public sealed class SettingsRequest
{
    public string? Name { get; init; }

    public string? City { get; init; }

    // Four window types exist, so ten is already more than any real request needs.
    // The limit only stops an absurdly long list from being processed.
    [MaxLength(10, ErrorMessage = "TimeWindowsInvalid")]
    public List<TimeWindowRequest>? TimeWindows { get; init; }

    public HouseholdSettings ToSettings() => new(
        Name ?? "",
        City ?? "",
        (TimeWindows ?? []).Select(w => new TimeWindowSetting(w.Type!.Value, w.StartTime, w.EndTime)).ToList());
}

public sealed class TimeWindowRequest
{
    // Nullable and required on purpose: a missing type must not silently turn into the first
    // value of the enum ("Main").
    [Required(ErrorMessage = "WindowTypeInvalid")]
    public TimeWindowType? Type { get; init; }

    public TimeOnly? StartTime { get; init; }

    public TimeOnly? EndTime { get; init; }
}
