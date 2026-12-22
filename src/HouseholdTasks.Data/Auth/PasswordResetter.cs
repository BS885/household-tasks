using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Data.Auth;

public class PasswordResetter(UserManager<AppUser> userManager) : IPasswordResetter
{
    public async Task<string?> FindUserIdAsync(string normalizedEmail) =>
        (await userManager.FindByEmailAsync(normalizedEmail))?.Id;

    public async Task<PasswordResetResult> ResetAsync(string userId, string token, string newPassword)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return new PasswordResetResult(["InvalidToken"]);
        }

        // Identity checks the token first and then the password rules. A wrong password does not
        // use up the token, so the user can try again with the same link.
        // A successful reset also changes the security stamp, which makes old sign-ins invalid.
        var result = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            return new PasswordResetResult(result.Errors.Select(e => e.Code).ToList());
        }

        // The link came to the user's mailbox, so this also proves the email address is theirs.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await userManager.UpdateAsync(user);
        }

        // A reset also unlocks the account. Otherwise someone who keeps failing on purpose could keep
        // the real user locked out, and resetting the password would not help her.
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);

        return new PasswordResetResult([]);
    }
}
