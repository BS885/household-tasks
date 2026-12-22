using Microsoft.AspNetCore.Http;

namespace HouseholdTasks.Web.Auth;

public static class CsrfServiceCollectionExtensions
{
    // Settings of the anti-CSRF token (spec 12). The server hands out a token, and the React app
    // sends it back in a header on every request that changes data. A page on another site
    // cannot read our token, so it cannot make a request that the server accepts.
    // This only sets the options. The check itself is a global filter, added in Program.cs.
    public static IServiceCollection AddCsrfProtection(this IServiceCollection services, bool secureCookies)
    {
        services.AddAntiforgery(options =>
        {
            // The name of the header that carries the token.
            options.HeaderName = "X-CSRF-TOKEN";

            // The antiforgery cookie holds the other half of the token. The browser sends it by itself,
            // but the page's scripts never need to read it, so it is HttpOnly.
            options.Cookie.Name = "HouseholdTasks.Antiforgery";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;

            // Same rule as the sign-in cookie: Secure by default, off only in docker-compose and tests,
            // which have no HTTPS.
            options.Cookie.SecurePolicy = secureCookies ? CookieSecurePolicy.Always : CookieSecurePolicy.None;
        });

        return services;
    }
}
