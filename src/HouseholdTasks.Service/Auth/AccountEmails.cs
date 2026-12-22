using HouseholdTasks.Core.Notifications;

namespace HouseholdTasks.Service.Auth;

/// <summary>The texts of the emails the system sends about an account (Hebrew, plain text).</summary>
public static class AccountEmails
{
    public static EmailMessage Confirmation(string to, string link) => new(
        to,
        "אימות כתובת המייל",
        $"""
        שלום,

        קיבלנו בקשת הרשמה למערכת. כדי להשלים אותה, יש ללחוץ על הקישור:

        {link}

        הקישור תקף ליום אחד. אם הבקשה לא הייתה שלך, אפשר להתעלם מהמייל הזה.
        """);
}
