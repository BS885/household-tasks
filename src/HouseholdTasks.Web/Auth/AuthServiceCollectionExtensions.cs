using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data;
using HouseholdTasks.Data.Auth;
using HouseholdTasks.Service.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Web.Auth;

public static class AuthServiceCollectionExtensions
{
    /// <summary>
    /// Registers ASP.NET Core Identity (users, passwords, sign-in) and the
    /// "current household" that is read from the sign-in cookie.
    /// </summary>
    /// <param name="secureCookies">
    /// When true the cookie is sent only over HTTPS. Must be true in production;
    /// local Docker runs over plain HTTP, so it is switched off there.
    /// </param>
    /// <param name="publicBaseUrl">The public address of the site, used to build links in emails.</param>
    /// <param name="googleClientId">From the Google OAuth client. Empty means Google sign-in is switched off.</param>
    /// <param name="googleClientSecret">From the Google OAuth client. Never log it or put it in git.</param>
    public static IServiceCollection AddAuth(
        this IServiceCollection services,
        bool secureCookies,
        string publicBaseUrl,
        string? googleClientId = null,
        string? googleClientSecret = null)
    {
        // Lets ClaimsCurrentHousehold reach the current request (and its user).
        services.AddHttpContextAccessor();

        services
            .AddIdentityCore<AppUser>(options =>
            {
                // Password: long matters more than complicated. No "must contain a symbol" rules.
                options.Password.RequiredLength = 10;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;

                // One account per email, and the email must be confirmed before sign-in.
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = true;

                // Lock the account for 15 minutes after 5 wrong passwords in a row. A successful
                // sign-in resets the count. The lock is per account, so it also stops an attacker
                // who changes addresses (the rate limiter works per address).
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddClaimsPrincipalFactory<HouseholdClaimsPrincipalFactory>()
            .AddSignInManager()
            .AddDefaultTokenProviders();

        // Keep the cookie encryption keys in the database instead of inside the container.
        // Otherwise every new container creates new keys and everyone is signed out.
        services
            .AddDataProtection()
            .SetApplicationName("household-tasks")
            .PersistKeysToDbContext<AppDbContext>();

        // Sign-in by cookie. This also registers the data-protection (encryption) services.
        var authentication = services.AddAuthentication(IdentityConstants.ApplicationScheme);
        authentication.AddIdentityCookies();

        // Google sign-in. Added only when both values exist, so the site works without Google.
        if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
        {
            authentication.AddGoogle(options =>
            {
                options.ClientId = googleClientId;
                options.ClientSecret = googleClientSecret;

                // Google's answer is kept for a few minutes in Identity's temporary "external" cookie.
                // Our own code then decides (approved list, account) and signs in with the normal cookie.
                options.SignInScheme = IdentityConstants.ExternalScheme;

                // Google sends the browser back to this address on our site (the default is /signin-google).
                // It must be written in the Google console as an Authorized redirect URI.
                options.CallbackPath = "/signin-google";

                // The default is SameSite=None, which browsers accept only over HTTPS. Local Docker uses
                // plain HTTP, so we use Lax: it is still sent when Google redirects back with a GET.
                // Ask Google's answer to include "email_verified" and keep it as a claim. We trust the
                // email only when this is true.
                options.ClaimActions.MapJsonKey(GoogleLogin.EmailVerifiedClaim, "email_verified");

                // If the person presses "Cancel" at Google, or Google reports an error, do not crash
                // with a 500: go back to the login page, like every other Google failure.
                options.Events.OnRemoteFailure = context =>
                {
                    // The reason is for the server log only (for example "Correlation failed" or
                    // "access_denied"). It does not contain secrets. The browser just goes to the login page.
                    context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("HouseholdTasks.GoogleSignIn")
                        .LogWarning("Google sign-in failed at Google's handler: {Reason}", context.Failure?.Message);

                    context.Response.Redirect("/login?google=0");
                    context.HandleResponse();
                    return Task.CompletedTask;
                };

                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = secureCookies
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
            });
        }

        services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;                  // JavaScript cannot read it (protects against XSS theft)
            options.Cookie.SameSite = SameSiteMode.Lax;      // not sent on cross-site POSTs (helps against CSRF)
            options.Cookie.SecurePolicy = secureCookies
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;

            options.ExpireTimeSpan = TimeSpan.FromDays(14);  // 14 days from the last use
            options.SlidingExpiration = true;

            // This is an API for a React app: answer 401/403 instead of redirecting to a login page.
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });

        // Needed by app.UseAuthorization(): the services that decide what a signed-in user may do.
        services.AddAuthorization();

        services.AddScoped<ICurrentHousehold, ClaimsCurrentHousehold>();

        // Sign-up: the use case (Service) and the parts it needs (implemented in Data).
        services.AddScoped<IAllowedEmailList, AllowedEmailList>();
        services.AddScoped<IAccountCreator, AccountCreator>();
        services.AddScoped<IEmailConfirmer, EmailConfirmer>();
        services.AddScoped<RegistrationService>();
        services.AddScoped<EmailConfirmationService>();

        // Sign in with Google: the rules (Service) and the accounts side (Data).
        services.AddScoped<IExternalAccountStore, ExternalAccountStore>();
        services.AddScoped<GoogleSignInService>();
        services.AddScoped<GoogleLogin>();

        services.AddScoped<IPasswordResetter, PasswordResetter>();

        // Sign-in, sign-out and "who am I".
        services.AddScoped<IAccountSignIn, IdentityAccountSignIn>();
        services.AddScoped<IAccountReader, AccountReader>();

        // Export of the account data and deletion of the account.
        services.AddScoped<IAccountDataStore, AccountDataStore>();
        services.AddScoped<AccountService>();

        // By default the security stamp (which changes when the password is reset) is checked only
        // every 30 minutes, so an old cookie would keep working for that long. Zero means it is
        // checked on every request: a small database query, worth it for this size of system.
        services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);
        services.AddScoped<PasswordResetService>();
        services.AddScoped<IPasswordResetLinkFactory>(provider =>
            new PasswordResetLinkFactory(provider.GetRequiredService<UserManager<AppUser>>(), publicBaseUrl));

        // The link in the confirmation email points at this site, so it needs the public address.
        services.AddScoped<IConfirmationLinkFactory>(provider =>
            new ConfirmationLinkFactory(provider.GetRequiredService<UserManager<AppUser>>(), publicBaseUrl));

        return services;
    }
}
