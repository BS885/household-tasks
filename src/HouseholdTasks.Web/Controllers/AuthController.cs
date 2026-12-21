using HouseholdTasks.Service.Auth;
using HouseholdTasks.Web.Auth;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdTasks.Web.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(RegistrationService registration) : ControllerBase
{
    // The same text for approved, not approved and already registered emails.
    private const string RegisterAcceptedMessage = "אם הכתובת מאושרת להרשמה, יישלח אליה מייל לאימות החשבון.";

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
}
