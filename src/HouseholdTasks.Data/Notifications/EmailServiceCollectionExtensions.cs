using HouseholdTasks.Core.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Data.Notifications;

public static class EmailServiceCollectionExtensions
{
    /// <summary>Registers the email sender. Stops the app at startup if the mail settings are missing.</summary>
    public static IServiceCollection AddEmail(this IServiceCollection services, SmtpOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host)
            || options.Port <= 0
            || string.IsNullOrWhiteSpace(options.FromAddress))
        {
            throw new InvalidOperationException(
                "Email settings are missing. Set Email:Smtp:Host, Email:Smtp:Port and Email:Smtp:FromAddress.");
        }

        services.AddSingleton(options);
        services.AddScoped<IEmailSender, SmtpEmailSender>();
        return services;
    }
}
