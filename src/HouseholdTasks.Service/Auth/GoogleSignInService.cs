using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Service.Auth;

/// <param name="UserId">The user to sign in. Null for every kind of failure.</param>
/// <param name="FailureReason">
/// Why it failed, only for the server log. It must never reach the browser, because it would show
/// which emails are approved. Null on success.
/// </param>
public sealed record GoogleSignInResult(string? UserId, string? FailureReason = null)
{
    public bool Succeeded => UserId is not null;
}

/// <summary>
/// The "sign in with Google" use case. Like register and login, every failure looks the same,
/// so nobody can learn which emails are approved or have an account.
/// </summary>
public class GoogleSignInService(IAllowedEmailList allowedEmails, IExternalAccountStore accounts)
{
    private const int MaxHouseholdNameLength = 100;

    public async Task<GoogleSignInResult> SignInAsync(GoogleProfile profile, CancellationToken cancellationToken = default)
    {
        // Without Google's confirmation that the person owns the email we cannot trust it:
        // anyone could claim someone else's address.
        if (!profile.EmailVerified || string.IsNullOrWhiteSpace(profile.Email) || string.IsNullOrWhiteSpace(profile.Subject))
        {
            return Failed("EmailNotVerifiedOrMissing");
        }

        // Sign-up is for approved emails only, also through Google. We check it every time,
        // so removing an address from the list stops its Google sign-in too.
        var email = EmailNormalizer.Normalize(profile.Email);
        if (!await allowedEmails.ContainsAsync(email, cancellationToken))
        {
            return Failed("EmailNotApproved");
        }

        // 1. This Google account was used before.
        var userId = await accounts.FindUserIdByLoginAsync(ExternalLoginProviders.Google, profile.Subject);
        if (userId is not null)
        {
            return new GoogleSignInResult(userId);
        }

        // 2. An account with this email exists (for example one made with a password): link Google to it.
        userId = await accounts.FindUserIdByEmailAsync(email);
        if (userId is not null)
        {
            await accounts.LinkAsync(userId, ExternalLoginProviders.Google, profile.Subject);
            return new GoogleSignInResult(userId);
        }

        // 3. A brand new person: create the account and the household.
        userId = await accounts.CreateAsync(
            email, ExternalLoginProviders.Google, profile.Subject, DefaultHouseholdName(profile.DisplayName));

        return userId is null ? Failed("AccountCreationFailed") : new GoogleSignInResult(userId);
    }

    // There is no "household name" field on Google sign-in, so we suggest one. It can be changed in settings.
    private static string DefaultHouseholdName(string? displayName)
    {
        var firstName = displayName?.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var name = string.IsNullOrEmpty(firstName) ? "הבית שלי" : $"הבית של {firstName}";
        return name.Length > MaxHouseholdNameLength ? name[..MaxHouseholdNameLength] : name;
    }

    private static GoogleSignInResult Failed(string reason) => new(null, reason);
}
