namespace HouseholdTasks.Core.Auth;

/// <summary>Names of outside sign-in providers. They must match the names Identity uses.</summary>
public static class ExternalLoginProviders
{
    public const string Google = "Google";
}

/// <summary>What Google told us about the person who just signed in there.</summary>
/// <param name="Subject">Google's own permanent id for this person. It never changes, even if the email does.</param>
/// <param name="EmailVerified">True when Google itself checked that the person owns this email.</param>
/// <param name="DisplayName">The name on the Google account. May be missing.</param>
public sealed record GoogleProfile(string Subject, string Email, bool EmailVerified, string? DisplayName);

/// <summary>The accounts side of "sign in with an outside provider". The rules live in the Service.</summary>
public interface IExternalAccountStore
{
    /// <summary>The user that is already linked to this provider account, or null.</summary>
    Task<string?> FindUserIdByLoginAsync(string provider, string providerKey);

    /// <summary>The user with this email (any way it was created), or null.</summary>
    Task<string?> FindUserIdByEmailAsync(string normalizedEmail);

    /// <summary>
    /// Links the provider account to an existing user and marks the email as confirmed
    /// (the provider already checked it). If the email was NOT confirmed before, the password is
    /// removed: it was set by someone who never proved they own the email.
    /// </summary>
    Task LinkAsync(string userId, string provider, string providerKey);

    /// <summary>
    /// Creates the user (no password, email confirmed), the household and the profile together,
    /// all of it or none of it. Returns the new user id, or null when the email is taken meanwhile.
    /// </summary>
    Task<string?> CreateAsync(string normalizedEmail, string provider, string providerKey, string householdName);
}
