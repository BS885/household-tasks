using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Service.Auth;
using HouseholdTasks.Web.Auth;
using HouseholdTasks.Web.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HouseholdTasks.Web.Controllers;

// Export of the account data and deletion of the account (spec 3.1 and 12). Only a signed-in user may
// use these endpoints. Neither the user nor the household is taken from the request: the user id comes
// from the sign-in cookie, and the store reads the household from it too.
[ApiController]
[Authorize]
[Route("api/account")]
public class AccountController(
    AccountService accounts,
    IAccountSignIn accountSignIn,
    ILogger<AccountController> logger) : ControllerBase
{
    // A readable file: indented, with the names of the enums ("Main") and camelCase property names.
    private static readonly JsonSerializerOptions ExportJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    // Downloads everything we keep about the account and the household, as one JSON file.
    // It is a GET because it only reads. The answer must not be kept by any cache, because it holds
    // personal data.
    [HttpGet("export")]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        var export = await accounts.ExportAsync(UserId, cancellationToken);

        // Signed in, but without a household we can read: treat it as not signed in (same as "me").
        if (export is null)
        {
            return Unauthorized();
        }

        Response.Headers.CacheControl = "no-store";
        var fileName = $"household-tasks-export-{export.ExportedAt:yyyy-MM-dd}.json";
        return File(JsonSerializer.SerializeToUtf8Bytes(export, ExportJson), "application/json", fileName);
    }

    // Deleting cannot be undone. The person confirms with her own email, and with her password when the
    // account has one. It is limited like sign-in, so a stolen cookie cannot be used to guess the password.
    // A POST and not a DELETE: it carries a body, and the anti-CSRF filter protects it like every POST.
    [EnableRateLimiting(RateLimitPolicies.Login)]
    [HttpPost("delete")]
    public async Task<IActionResult> Delete(DeleteAccountRequest request, CancellationToken cancellationToken)
    {
        var result = await accounts.DeleteAsync(UserId, request.ConfirmEmail, request.Password, cancellationToken);

        if (result.Errors.Contains(AccountDeletionResult.AccountNotFound))
        {
            return Unauthorized();
        }

        if (!result.Succeeded)
        {
            // The person is signed in and these are her own details, so a specific code is fine here.
            foreach (var code in result.Errors)
            {
                var field = code == AccountDeletionResult.ConfirmationEmailMismatch
                    ? nameof(DeleteAccountRequest.ConfirmEmail)
                    : nameof(DeleteAccountRequest.Password);
                ModelState.AddModelError(field, code);
            }

            return ValidationProblem(ModelState);
        }

        // The user no longer exists, so the old cookie stops working anyway. We also remove it from the browser.
        await accountSignIn.SignOutAsync();

        // Only the fact. No email and nothing from the account (spec 12).
        logger.LogInformation("An account and its household were deleted");
        return NoContent();
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
