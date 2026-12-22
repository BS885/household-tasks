namespace HouseholdTasks.Core.Auth;

/// <param name="Errors">
/// Empty means the password was changed. Otherwise error codes: "InvalidToken" when the link is
/// wrong or old, or the password rule codes (such as "PasswordTooShort").
/// </param>
public sealed record PasswordResetResult(IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;
}

/// <summary>The account side of "I forgot my password".</summary>
public interface IPasswordResetter
{
    /// <summary>The id of the user with this email, or null when there is no such account.</summary>
    Task<string?> FindUserIdAsync(string normalizedEmail);

    /// <summary>Sets a new password when the token is valid.</summary>
    Task<PasswordResetResult> ResetAsync(string userId, string token, string newPassword);
}

/// <summary>Builds the full link that is put in the password reset email.</summary>
public interface IPasswordResetLinkFactory
{
    /// <returns>A full URL with a one-time token. It stops working after a day.</returns>
    Task<string> CreateAsync(string userId);
}
