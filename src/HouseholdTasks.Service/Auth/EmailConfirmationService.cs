using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Notifications;
using Microsoft.Extensions.Logging;

namespace HouseholdTasks.Service.Auth;

/// <summary>Everything about confirming an email address: sending the link, using it, sending it again.</summary>
public class EmailConfirmationService(
    IEmailConfirmer confirmer,
    IConfirmationLinkFactory confirmationLinks,
    IEmailSender emailSender,
    ILogger<EmailConfirmationService> logger)
{
    /// <summary>Sends the confirmation email. A failure is logged, never thrown (see below).</summary>
    public async Task SendConfirmationAsync(string email, string userId, CancellationToken cancellationToken = default)
    {
        // If the mail server is down we only log it. Answering with an error would show that this
        // email belongs to an account, which the callers must never reveal.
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

    /// <returns>True when the email is confirmed (now, or already before).</returns>
    public Task<bool> ConfirmAsync(string? userId, string? token)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(token))
        {
            return Task.FromResult(false);
        }

        return confirmer.ConfirmAsync(userId, token);
    }

    /// <summary>
    /// Sends a new confirmation email, only to an existing account that is not confirmed yet.
    /// It returns nothing, so the caller cannot tell whether an account exists.
    /// </summary>
    public async Task ResendAsync(string email, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = EmailNormalizer.Normalize(email);
        var userId = await confirmer.FindUnconfirmedUserIdAsync(normalizedEmail);
        if (userId is not null)
        {
            await SendConfirmationAsync(normalizedEmail, userId, cancellationToken);
        }
    }
}
