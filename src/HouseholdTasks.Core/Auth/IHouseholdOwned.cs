namespace HouseholdTasks.Core.Auth;

/// <summary>
/// Marks a row that belongs to one household. The database layer uses it to refuse
/// a write into a household other than the signed-in user's own.
/// Every future entity with a household_id (tasks, weeks and so on) must implement it.
/// </summary>
public interface IHouseholdOwned
{
    int HouseholdId { get; }
}
