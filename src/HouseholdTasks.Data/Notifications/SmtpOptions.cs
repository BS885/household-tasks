namespace HouseholdTasks.Data.Notifications;

/// <summary>Settings of the mail server, read from the "Email:Smtp" section of the configuration.</summary>
public sealed class SmtpOptions
{
    public string Host { get; set; } = "";
    public int Port { get; set; }

    /// <summary>The address and display name the email is sent from.</summary>
    public string FromAddress { get; set; } = "";
    public string FromName { get; set; } = "";

    /// <summary>False for Mailpit (plain, local). True for a real provider such as Brevo (port 587).</summary>
    public bool UseStartTls { get; set; }

    /// <summary>Only needed when the server asks for a login (a real provider). Never put them in git.</summary>
    public string? Username { get; set; }
    public string? Password { get; set; }
}
