namespace HouseholdTasks.Core.Auth;

// "No household is active". Always answers null, so queries return nothing.
// Used where there is no signed-in household: migrations design time, and temporarily in Web
// until sign-in is built (sub-step 2.4).
public class NoCurrentHousehold : ICurrentHousehold
{
    public int? HouseholdId => null;
}
