namespace HouseholdTasks.Core.Auth;

// An email address that is allowed to register (spec 3.1).
// Anyone not on this list cannot sign up, including through Google.
public class AllowedEmail
{
    public int Id { get; set; }

    // Stored in lower case so that comparing addresses is simple.
    public string Email { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
