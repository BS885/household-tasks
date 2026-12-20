namespace HouseholdTasks.Core.Auth;

// Links a signed-in user to her household.
// Core must not depend on ASP.NET Identity, so the Data layer
// connects this profile to the Identity user (sub-step 2.4).
public class UserProfile
{
    public int Id { get; set; }

    public int HouseholdId { get; set; }

    public Household? Household { get; set; }

    public string Email { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
