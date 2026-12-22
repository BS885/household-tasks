namespace HouseholdTasks.Core.Auth;

/// <summary>Signing in and out. It lives behind an interface because it needs the current web request.</summary>
public interface IAccountSignIn
{
    /// <summary>
    /// True when the user is now signed in. False for every kind of failure (unknown email,
    /// wrong password, email not confirmed), so the caller cannot tell them apart.
    /// </summary>
    Task<bool> SignInAsync(string email, string password);

    Task SignOutAsync();
}

/// <summary>What the app shows about the signed-in user.</summary>
public sealed record AccountInfo(string Email, int HouseholdId, string HouseholdName);

public interface IAccountReader
{
    /// <summary>
    /// The user's profile and household. Null when there is none in the current household
    /// (the household query filter applies), which the caller must treat as "not signed in".
    /// </summary>
    Task<AccountInfo?> GetAsync(string identityUserId, CancellationToken cancellationToken = default);
}
