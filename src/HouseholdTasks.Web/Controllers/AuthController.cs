using System.Security.Claims;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Service.Auth;
using HouseholdTasks.Web.Auth;
using HouseholdTasks.Web.RateLimiting;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HouseholdTasks.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(
    RegistrationService registration,
    EmailConfirmationService emailConfirmation,
    PasswordResetService passwordReset,
    IAccountSignIn accountSignIn,
    IAccountReader accountReader,
    GoogleSignInService googleSignIn,
    GoogleLogin googleLogin,
    ILogger<AuthController> logger)
    : ControllerBase
{
    // Where the browser lands after Google. Fixed paths, never an address taken from the request.
    private const string GoogleSucceededPath = "/";
    private const string GoogleFailedPath = "/login?google=0";
    // The same text for approved, not approved and already registered emails.
    private const string RegisterAcceptedMessage = "אם הכתובת מאושרת להרשמה, יישלח אליה מייל לאימות החשבון.";

    // The same text whether or not an account is waiting for confirmation.
    private const string ResendAcceptedMessage = "אם קיים חשבון שממתין לאימות, יישלח אליו מייל חדש.";

    // The same text whether or not an account with this email exists.
    private const string ForgotPasswordAcceptedMessage = "אם קיים חשבון עם הכתובת הזאת, יישלח אליו מייל לאיפוס הסיסמה.";

    private const string ResetSucceededMessage = "הסיסמה שונתה. אפשר להתחבר עם הסיסמה החדשה.";

    private const string LoginFailedMessage =
        "האימייל או הסיסמה שגויים, או שכתובת המייל עדיין לא אומתה.";

    // Gives the React app the anti-CSRF token to send in the X-CSRF-TOKEN header on every request that
    // changes data. It also sets the antiforgery cookie, which holds the other half of the token.
    // Open to everyone, because sign-in and sign-up need a token too. The token belongs to the
    // current identity, so the app asks for a new one after signing in and after signing out.
    // The antiforgery service already marks this answer as not cacheable.
    [HttpGet("csrf")]
    public IActionResult Csrf([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return Ok(new { token = tokens.RequestToken });
    }

    // [ApiController] already rejects a request that fails the attributes of RegisterRequest (400).
    [EnableRateLimiting(RateLimitPolicies.Register)]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken cancellationToken)
    {
        var result = await registration.RegisterAsync(
            request.Email!, request.Password!, request.HouseholdName!, cancellationToken);

        if (result.PasswordRejected)
        {
            foreach (var code in result.PasswordErrors)
            {
                ModelState.AddModelError(nameof(RegisterRequest.Password), code);
            }

            return ValidationProblem(ModelState);
        }

        return Ok(new { message = RegisterAcceptedMessage });
    }

    // Opened by clicking the link in the email, so the answer is a redirect to a page, not JSON.
    // The target is always one of two fixed paths, never an address taken from the request.
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
    {
        var confirmed = await emailConfirmation.ConfirmAsync(userId, token);
        return Redirect(confirmed ? "/login?emailConfirmed=1" : "/login?emailConfirmed=0");
    }

    [EnableRateLimiting(RateLimitPolicies.Email)]
    [HttpPost("resend-confirmation")]
    public async Task<IActionResult> ResendConfirmation(
        ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        await emailConfirmation.ResendAsync(request.Email!, cancellationToken);
        return Ok(new { message = ResendAcceptedMessage });
    }

    [EnableRateLimiting(RateLimitPolicies.Email)]
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(
        ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordReset.RequestAsync(request.Email!, cancellationToken);
        return Ok(new { message = ForgotPasswordAcceptedMessage });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request)
    {
        var result = await passwordReset.ResetAsync(request.UserId!, request.Token!, request.NewPassword!);
        if (!result.Succeeded)
        {
            // A wrong or old link goes under "Token"; password rule errors go under "NewPassword".
            foreach (var code in result.Errors)
            {
                var field = code == "InvalidToken" ? nameof(ResetPasswordRequest.Token) : nameof(ResetPasswordRequest.NewPassword);
                ModelState.AddModelError(field, code);
            }

            return ValidationProblem(ModelState);
        }

        return Ok(new { message = ResetSucceededMessage });
    }

    // Every failure gets this same answer: wrong password, no such account, or email not confirmed.
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var signedIn = await accountSignIn.SignInAsync(request.Email!, request.Password!);
        if (!signedIn)
        {
            return Unauthorized(new { message = LoginFailedMessage });
        }

        return NoContent();
    }

    // The React "sign in with Google" button is a normal link to this address (the browser leaves the
    // page, so this is a GET and not an API call). We send the browser to Google. When Google sign-in
    // is not configured we do not fail with an error page: the person lands on the login page.
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpGet("google/start")]
    public async Task<IActionResult> GoogleStart()
    {
        if (!await googleLogin.IsEnabledAsync())
        {
            return Redirect(GoogleFailedPath);
        }

        return Challenge(
            googleLogin.CreateChallengeProperties("/api/auth/google/callback"),
            ExternalLoginProviders.Google);
    }

    // Google sends the browser here, after the Google handler already checked the "state" and kept
    // Google's answer in a temporary cookie. Every failure ends on the same page with no explanation,
    // so nobody can learn which emails are approved or have an account.
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpGet("google/callback")]
    public async Task<IActionResult> GoogleCallback(CancellationToken cancellationToken)
    {
        var profile = await googleLogin.ReadProfileAsync();
        if (profile is null)
        {
            return Redirect(GoogleFailedPath);
        }

        var decision = await googleSignIn.SignInAsync(profile, cancellationToken);
        if (!decision.Succeeded)
        {
            // Only the server log gets the reason. The browser gets the same redirect every time.
            logger.LogWarning("Google sign-in refused: {Reason}", decision.FailureReason);
        }

        var signedIn = decision.Succeeded && await googleLogin.SignInAsync(decision.UserId!);

        await googleLogin.ClearExternalCookieAsync();
        return Redirect(signedIn ? GoogleSucceededPath : GoogleFailedPath);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await accountSignIn.SignOutAsync();
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var account = await accountReader.GetAsync(User.FindFirstValue(ClaimTypes.NameIdentifier)!, cancellationToken);

        // Signed in, but without a household we can read: treat it as not signed in.
        return account is null ? Unauthorized() : Ok(account);
    }
}
