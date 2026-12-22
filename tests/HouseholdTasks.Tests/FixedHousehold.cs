using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Tests;

// Pretends to be a specific household, as if its user were signed in.
public sealed class FixedHousehold(int householdId) : ICurrentHousehold
{
    public int? HouseholdId => householdId;
}
