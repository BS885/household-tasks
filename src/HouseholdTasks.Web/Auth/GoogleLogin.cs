using System.Security.Claims;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Web.Auth;

/// <summary>
/// The parts of Google sign-in that belong to the web request: starting the trip to Google,
/// reading Google's answer from the temporary cookie, and giving the normal sign-in cookie.
/// The rules (who may sign in) are in GoogleSignInService.
/// </summary>
public class GoogleLogin(
    SignInManager<AppUser> signInManager,
    UserManager<AppUser> userManager,
    IAuthenticationSchemeProvider schemes,
    IHttpContextAccessor httpContextAccessor,
    ILogger<GoogleLogin> logger)
{
    /// <summary>The custom claim that carries Google's "email_verified" (see AddAuth).</summary>
    public const string EmailVerifiedClaim = "urn:google:email_verified";

    /// <summary>False when no client id and secret were configured, so Google sign-in is switched off.</summary>
    public async Task<bool> IsEnabledAsync() =>
        await schemes.GetSchemeAsync(ExternalLoginProviders.Google) is not null;

    /// <summary>Settings for the trip to Google. Google sends the browser back to <paramref name="callbackPath"/>.</summary>
    public AuthenticationProperties CreateChallengeProperties(string callbackPath) =>
        signInManager.ConfigureExternalAuthenticationProperties(ExternalLoginProviders.Google, callbackPath);

    /// <summary>What Google said, read from the temporary cookie. Null when there is nothing valid there.</summary>
    public async Task<GoogleProfile?> ReadProfileAsync()
    {
        var info = await signInManager.GetExternalLoginInfoAsync();
        if (info is null || info.LoginProvider != ExternalLoginProviders.Google)
        {
            // Usually: the temporary cookie did not come back with the request, or it expired.
            logger.LogWarning("Google sign-in: no valid answer from Google in the temporary cookie");
            return null;
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (string.IsNullOrWhiteSpace(email))
        {
            logger.LogWarning("Google sign-in: the answer from Google has no email claim");
            return null;
        }

        // A missing claim means "not verified": we trust the email only when Google says so.
        var verifiedClaim = info.Principal.FindFirstValue(EmailVerifiedClaim);
        var verified = bool.TryParse(verifiedClaim, out var parsed) && parsed;
        if (!verified)
        {
            // The claim value is "true"/"false" or missing, never personal data, so it is safe to log.
            logger.LogWarning("Google sign-in: email_verified claim is {Claim}", verifiedClaim ?? "(missing)");
        }

        return new GoogleProfile(info.ProviderKey, email, verified, info.Principal.FindFirstValue(ClaimTypes.Name));
    }

    /// <summary>
    /// Gives the normal sign-in cookie to this user (14 days, like a password sign-in).
    /// False when the account may not sign in now (locked after wrong passwords).
    /// </summary>
    public async Task<bool> SignInAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || await userManager.IsLockedOutAsync(user) || !await signInManager.CanSignInAsync(user))
        {
            logger.LogWarning("Google sign-in: the account may not sign in now (missing, locked or email not confirmed)");
            return false;
        }

        await signInManager.SignInAsync(user, isPersistent: true);
        return true;
    }

    /// <summary>Deletes the temporary cookie that held Google's answer. It is not needed after the decision.</summary>
    public Task ClearExternalCookieAsync() =>
        httpContextAccessor.HttpContext!.SignOutAsync(IdentityConstants.ExternalScheme);
}
