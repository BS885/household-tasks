using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Core.Settings;

// A daily time window in which tasks may be scheduled (spec 3.2).
// It has only a start time and an end time, with no date, so it uses TimeOnly.
// The Saturday-night window has no start time of its own: it starts when Shabbat ends,
// which is calculated from the calendar. So the start time may be empty.
public class TimeWindow : IHouseholdOwned
{
    public int Id { get; set; }

    public int HouseholdId { get; set; }

    public Household? Household { get; set; }

    public TimeWindowType Type { get; set; }

    public TimeOnly? StartTime { get; set; }

    public TimeOnly EndTime { get; set; }
}
