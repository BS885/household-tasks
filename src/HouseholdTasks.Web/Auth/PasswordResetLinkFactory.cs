using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Web.Auth;

/// <summary>
/// Builds the link in the password reset email. It points at a page of the React app,
/// where the user types the new password.
/// </summary>
public class PasswordResetLinkFactory(UserManager<AppUser> userManager, string publicBaseUrl) : IPasswordResetLinkFactory
{
    public async Task<string> CreateAsync(string userId)
    {
        var user = await userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException("Cannot build a reset link: the user does not exist.");

        var token = await userManager.GeneratePasswordResetTokenAsync(user);

        return $"{publicBaseUrl.TrimEnd('/')}/reset-password"
               + $"?userId={Uri.EscapeDataString(user.Id)}&token={Uri.EscapeDataString(token)}";
    }
}
