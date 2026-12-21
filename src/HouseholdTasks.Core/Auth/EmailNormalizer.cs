namespace HouseholdTasks.Core.Auth;

/// <summary>
/// One place that decides how an email address is written before we store or compare it.
/// The approved list and the sign-up check must use the same rule, or "Dana@x.com"
/// and "dana@x.com" would be treated as two different people.
/// </summary>
public static class EmailNormalizer
{
    public static string Normalize(string email) => email.Trim().ToLowerInvariant();
}
