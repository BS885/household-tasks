namespace HouseholdTasks.Core.Auth;

/// <summary>The account-side of email confirmation: checking a token and finding who needs one.</summary>
public interface IEmailConfirmer
{
    /// <summary>Marks the email as confirmed when the token is valid. False for anything else.</summary>
    Task<bool> ConfirmAsync(string userId, string token);

    /// <summary>The id of the user with this email, only if the email is not confirmed yet.</summary>
    Task<string?> FindUnconfirmedUserIdAsync(string normalizedEmail);
}
