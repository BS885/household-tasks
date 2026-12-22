using HouseholdTasks.Service.Auth;
using HouseholdTasks.Web.Auth;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdTasks.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(RegistrationService registration, EmailConfirmationService emailConfirmation)
    : ControllerBase
{
    // The same text for approved, not approved and already registered emails.
    private const string RegisterAcceptedMessage = "אם הכתובת מאושרת להרשמה, יישלח אליה מייל לאימות החשבון.";

    // The same text whether or not an account is waiting for confirmation.
    private const string ResendAcceptedMessage = "אם קיים חשבון שממתין לאימות, יישלח אליו מייל חדש.";

    // [ApiController] already rejects a request that fails the attributes of RegisterRequest (400).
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

    [HttpPost("resend-confirmation")]
    public async Task<IActionResult> ResendConfirmation(
        ResendConfirmationRequest request, CancellationToken cancellationToken)
    {
        await emailConfirmation.ResendAsync(request.Email!, cancellationToken);
        return Ok(new { message = ResendAcceptedMessage });
    }
}
