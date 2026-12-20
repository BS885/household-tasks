namespace HouseholdTasks.Core.Auth;

// Tells the data layer which household the current request belongs to.
// Core only defines the contract. Web provides the real answer (from the sign-in cookie).
public interface ICurrentHousehold
{
    // Null means no household is active. Queries then return nothing (fail closed).
    int? HouseholdId { get; }
}
