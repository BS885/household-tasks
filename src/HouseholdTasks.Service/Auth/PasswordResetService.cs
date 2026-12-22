using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace HouseholdTasks.Service.Auth;

/// <summary>"I forgot my password": sending the reset link, and setting the new password.</summary>
public class PasswordResetService(
    IPasswordResetter resetter,
    IPasswordResetLinkFactory resetLinks,
    IEmailSender emailSender,
    ILogger<PasswordResetService> logger)
{
    /// <summary>
    /// Sends a reset email, only when an account with this email exists. It returns nothing,
    /// so the caller cannot tell whether the account exists. A mail failure is logged, not thrown.
    /// </summary>
    public async Task RequestAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);
        var userId = await resetter.FindUserIdAsync(normalizedEmail);
        if (userId is null)
        {
            return;
        }

        try
        {
            var link = await resetLinks.CreateAsync(userId);
            await emailSender.SendAsync(AccountEmails.PasswordReset(normalizedEmail, link), cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not send the password reset email for user {UserId}", userId);
        }
    }

    public Task<PasswordResetResult> ResetAsync(string userId, string token, string newPassword) =>
        resetter.ResetAsync(userId, token, newPassword);
}
