using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Service.Auth;

/// <param name="Errors">Empty means the account was deleted. Otherwise error codes, not texts.</param>
public sealed record AccountDeletionResult(IReadOnlyList<string> Errors)
{
    public bool Succeeded => Errors.Count == 0;

    public const string AccountNotFound = "AccountNotFound";
    public const string ConfirmationEmailMismatch = "ConfirmationEmailMismatch";
    public const string PasswordRequired = "PasswordRequired";
    public const string PasswordIncorrect = "PasswordIncorrect";

    internal static AccountDeletionResult Failed(string code) => new([code]);
}

/// <summary>Export of the account data and deletion of the account (spec 3.1 and 12).</summary>
public class AccountService(IAccountDataStore store)
{
    /// <returns>Null when there is no account we can read ("not signed in").</returns>
    public Task<AccountExport?> ExportAsync(string userId, CancellationToken cancellationToken = default) =>
        store.GetExportAsync(userId, cancellationToken);

    /// <summary>
    /// Deleting cannot be undone, so it needs a confirmation: the person types her own email, and
    /// an account that has a password also needs the current password. A Google-only account has no
    /// password, so only the email is asked.
    /// </summary>
    public async Task<AccountDeletionResult> DeleteAsync(
        string userId, string? confirmEmail, string? password, CancellationToken cancellationToken = default)
    {
        var account = await store.GetSummaryAsync(userId, cancellationToken);
        if (account is null)
        {
            return AccountDeletionResult.Failed(AccountDeletionResult.AccountNotFound);
        }

        // The email is checked first, so a typo never counts as a wrong password.
        if (EmailNormalizer.Normalize(confirmEmail ?? "") != EmailNormalizer.Normalize(account.Email))
        {
            return AccountDeletionResult.Failed(AccountDeletionResult.ConfirmationEmailMismatch);
        }

        if (account.HasPassword)
        {
            if (string.IsNullOrEmpty(password))
            {
                return AccountDeletionResult.Failed(AccountDeletionResult.PasswordRequired);
            }

            if (!await store.VerifyPasswordAsync(userId, password))
            {
                return AccountDeletionResult.Failed(AccountDeletionResult.PasswordIncorrect);
            }
        }

        // False means the household disappeared in the meantime: nothing was deleted by us.
        return await store.DeleteAsync(userId, cancellationToken)
            ? new AccountDeletionResult([])
            : AccountDeletionResult.Failed(AccountDeletionResult.AccountNotFound);
    }
}
