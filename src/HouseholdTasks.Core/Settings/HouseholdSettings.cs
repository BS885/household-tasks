namespace HouseholdTasks.Core.Settings;

/// <summary>
/// One time window as the user sees it on the settings screen. A window that was never set
/// has both times empty. The Saturday-night window never has a start time (it starts when
/// Shabbat ends), so only its end time is used.
/// </summary>
public sealed record TimeWindowSetting(TimeWindowType Type, TimeOnly? StartTime, TimeOnly? EndTime);

/// <summary>The settings of one household (spec 3): its name, its city and its four time windows.</summary>
public sealed record HouseholdSettings(string Name, string City, IReadOnlyList<TimeWindowSetting> TimeWindows);
