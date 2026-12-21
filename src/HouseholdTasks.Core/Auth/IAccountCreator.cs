namespace HouseholdTasks.Core.Auth;

public enum AccountCreationStatus
{
    Created,
    AlreadyRegistered,
}

/// <param name="UserId">The new Identity user id. Null when nothing was created.</param>
public sealed record AccountCreationResult(AccountCreationStatus Status, string? UserId);

/// <summary>Creates a whole new account: the user, their household and the link between them.</summary>
public interface IAccountCreator
{
    /// <summary>
    /// Checks a password against the password rules. It does not depend on the email,
    /// so the answer is the same for everyone.
    /// </summary>
    /// <returns>Error codes such as "PasswordTooShort". Empty when the password is fine.</returns>
    Task<IReadOnlyList<string>> ValidatePasswordAsync(string password);

    /// <summary>
    /// Creates the user, the household and the profile together: all of it, or none of it.
    /// </summary>
    Task<AccountCreationResult> CreateAsync(string normalizedEmail, string password, string householdName);
}
