using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace HouseholdTasks.Service.Auth;

/// <param name="PasswordErrors">
/// Empty means "accepted". Note that accepted does NOT mean an account was created:
/// the answer is the same for approved, not approved and already registered emails.
/// </param>
public sealed record RegistrationResult(IReadOnlyList<string> PasswordErrors)
{
    public bool PasswordRejected => PasswordErrors.Count > 0;
}

/// <summary>The sign-up use case: only approved emails get an account.</summary>
public class RegistrationService(
    IAllowedEmailList allowedEmails,
    IAccountCreator accountCreator,
    IConfirmationLinkFactory confirmationLinks,
    IEmailSender emailSender,
    ILogger<RegistrationService> logger)
{
    public async Task<RegistrationResult> RegisterAsync(
        string email, string password, string householdName, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);

        // The password is checked BEFORE the approved list. Otherwise a weak password would be
        // reported only for approved emails, and anyone could use that to guess who is on the list.
        var passwordErrors = await accountCreator.ValidatePasswordAsync(password);
        if (passwordErrors.Count > 0)
        {
            return new RegistrationResult(passwordErrors);
        }

        if (await allowedEmails.ContainsAsync(normalizedEmail, cancellationToken))
        {
            // Created or already registered: the caller must not be able to tell the difference.
            var created = await accountCreator.CreateAsync(normalizedEmail, password, householdName.Trim());

            // The confirmation email is sent only for a brand new account.
            if (created.Status == AccountCreationStatus.Created)
            {
                await SendConfirmationAsync(normalizedEmail, created.UserId!, cancellationToken);
            }
        }

        return new RegistrationResult([]);
    }

    private async Task SendConfirmationAsync(string email, string userId, CancellationToken cancellationToken)
    {
        // If the mail server is down we only log it. Answering with an error here would show that
        // this email is approved. The account exists, and sending again (part 5-3) fixes it.
        try
        {
            var link = await confirmationLinks.CreateAsync(userId);
            await emailSender.SendAsync(AccountEmails.Confirmation(email, link), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not send the confirmation email for user {UserId}", userId);
        }
    }
}
