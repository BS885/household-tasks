namespace HouseholdTasks.Core.Auth;

/// <summary>
/// Names of the custom claims we put in the sign-in cookie.
/// Shared by the code that writes the claim (Data) and the code that reads it (Web).
/// </summary>
public static class HouseholdClaimTypes
{
    /// <summary>The id of the household the signed-in user belongs to.</summary>
    public const string HouseholdId = "household_id";
}
