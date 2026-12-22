namespace HouseholdTasks.Core.Notifications;

/// <summary>One plain-text email.</summary>
public sealed record EmailMessage(string To, string Subject, string TextBody);

/// <summary>
/// The only way the rest of the system sends email. It does not know how the email travels:
/// local development uses Mailpit, production will use Brevo (step 8), both behind this interface.
/// </summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
