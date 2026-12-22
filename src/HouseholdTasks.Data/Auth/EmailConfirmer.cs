using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Data.Auth;

public class EmailConfirmer(UserManager<AppUser> userManager) : IEmailConfirmer
{
    public async Task<bool> ConfirmAsync(string userId, string token)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return false;
        }

        // Clicking the link twice is fine: the token is one-time, so the second click would fail
        // even though the email is already confirmed. That is not an error for the user.
        if (user.EmailConfirmed)
        {
            return true;
        }

        var result = await userManager.ConfirmEmailAsync(user, token);
        return result.Succeeded;
    }

    public async Task<string?> FindUnconfirmedUserIdAsync(string normalizedEmail)
    {
        var user = await userManager.FindByEmailAsync(normalizedEmail);
        return user is { EmailConfirmed: false } ? user.Id : null;
    }
}
