using HouseholdTasks.Core.Settings;

namespace HouseholdTasks.Core.Auth;

// What the "export my data" file contains (spec 3.1). It is a copy of what we keep about the
// household, nothing more. It must never hold a password hash, a token, a key or the Google id.
// Later steps add their own data here (tasks, laundry), so the file always shows everything we keep.
public sealed record AccountExport(
    DateTime ExportedAt,
    ExportedAccount Account,
    ExportedHousehold Household,
    IReadOnlyList<TimeWindowSetting> TimeWindows);

/// <param name="SignInMethods">For example "Password" and "Google". Only the names, never the secrets.</param>
public sealed record ExportedAccount(string Email, DateTime CreatedAt, IReadOnlyList<string> SignInMethods);

public sealed record ExportedHousehold(string Name, string City, DateTime CreatedAt);

/// <summary>What the delete rules need to know about the signed-in account.</summary>
/// <param name="HasPassword">False for an account that signs in only with Google.</param>
public sealed record AccountSummary(string Email, bool HasPassword);

/// <summary>
/// Reads, exports and deletes the account of the signed-in user and her household. Like the other
/// stores, it never takes a household id: the household comes from the sign-in cookie, so one
/// household can never reach another.
/// </summary>
public interface IAccountDataStore
{
    /// <returns>Null when the user has no household we can read (treated as "not signed in").</returns>
    Task<AccountSummary?> GetSummaryAsync(string userId, CancellationToken cancellationToken = default);

    /// <returns>Null when the user has no household we can read.</returns>
    Task<AccountExport?> GetExportAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the password. A wrong one counts toward the temporary account lock (same as sign-in),
    /// and a locked account always answers false.
    /// </summary>
    Task<bool> VerifyPasswordAsync(string userId, string password);

    /// <summary>
    /// Deletes the user, her sign-in data (including Google links) and the whole household with
    /// everything that hangs from it, all together or not at all. The approved email list is not touched.
    /// </summary>
    /// <returns>False when there was nothing to delete (no household we can read).</returns>
    Task<bool> DeleteAsync(string userId, CancellationToken cancellationToken = default);
}
