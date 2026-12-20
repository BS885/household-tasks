using HouseholdTasks.Core.Settings;

namespace HouseholdTasks.Core.Auth;

// The household. All user data hangs from it through HouseholdId (spec 8),
// which later allows sharing one household between several users.
public class Household
{
    public int Id { get; set; }

    public string Name { get; set; } = "";

    // Free text for now. Step 3 replaces it with a closed list of cities.
    public string City { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    public List<UserProfile> Users { get; set; } = new();

    public List<TimeWindow> TimeWindows { get; set; } = new();
}
