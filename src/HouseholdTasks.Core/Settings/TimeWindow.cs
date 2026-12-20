using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Core.Settings;

// A daily time window in which tasks may be scheduled (spec 3.2).
// It has only a start time and an end time, with no date, so it uses TimeOnly.
public class TimeWindow
{
    public int Id { get; set; }

    public int HouseholdId { get; set; }

    public Household? Household { get; set; }

    public TimeWindowType Type { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
