using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Web.Auth;

/// <summary>
/// Builds the link in the confirmation email. It lives in Web because the link points at
/// an endpoint of this web app, and only Web knows the public address of the site.
/// </summary>
public class ConfirmationLinkFactory(UserManager<AppUser> userManager, string publicBaseUrl) : IConfirmationLinkFactory
{
    public async Task<string> CreateAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException("Cannot build a confirmation link: the user does not exist.");

        // A one-time token made by Identity. EscapeDataString protects characters such as + / =
        // that would otherwise break the link.
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);

        return $"{publicBaseUrl.TrimEnd('/')}/api/auth/confirm-email"
               + $"?userId={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(token)}";
    }
}
