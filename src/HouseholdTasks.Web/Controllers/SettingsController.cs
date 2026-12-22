using HouseholdTasks.Service.Settings;
using HouseholdTasks.Web.Settings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HouseholdTasks.Web.Controllers;

// Only a signed-in user may use these endpoints. The household is never taken from the request:
// the store reads it from the sign-in cookie.
[ApiController]
[Authorize]
[Route("api/settings")]
public class SettingsController(SettingsService settings) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var current = await settings.GetAsync(cancellationToken);

        // Signed in, but without a household we can read: treat it as not signed in (same as "me").
        return current is null ? Unauthorized() : Ok(current);
    }

    [HttpPut]
    public async Task<IActionResult> Put(SettingsRequest request, CancellationToken cancellationToken)
    {
        var result = await settings.SaveAsync(request.ToSettings(), cancellationToken);

        if (result.Errors.Contains("HouseholdNotFound"))
        {
            return Unauthorized();
        }

        if (!result.Succeeded)
        {
            foreach (var code in result.Errors)
            {
                ModelState.AddModelError(FieldOf(code), code);
            }

            return ValidationProblem(ModelState);
        }

        // Answer with what is really stored (trimmed values, all four windows).
        var saved = await settings.GetAsync(cancellationToken);
        return saved is null ? Unauthorized() : Ok(saved);
    }

    // Tells React under which field to show each error code.
    private static string FieldOf(string code) => code switch
    {
        _ when code.StartsWith("HouseholdName") => nameof(SettingsRequest.Name),
        _ when code.StartsWith("City") => nameof(SettingsRequest.City),
        _ => nameof(SettingsRequest.TimeWindows)
    };
}
