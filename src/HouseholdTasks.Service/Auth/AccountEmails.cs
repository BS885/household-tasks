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

    public static EmailMessage PasswordReset(string to, string link) => new(
        to,
        "איפוס סיסמה",
        $"""
        שלום,

        קיבלנו בקשה לאיפוס הסיסמה. כדי לבחור סיסמה חדשה, יש ללחוץ על הקישור:

        {link}

        הקישור תקף ליום אחד. אם הבקשה לא הייתה שלך, אפשר להתעלם מהמייל הזה, והסיסמה הנוכחית לא תשתנה.
        """);
}
