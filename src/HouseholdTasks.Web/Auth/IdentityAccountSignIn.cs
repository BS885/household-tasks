using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Web.Auth;

public class IdentityAccountSignIn(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager)
    : IAccountSignIn
{
    public async Task<bool> SignInAsync(string email, string password)
    {
        var user = await userManager.FindByEmailAsync(EmailNormalizer.Normalize(email));
        if (user is null)
        {
            // Hashing a password is slow on purpose. If we skipped it for unknown emails, the answer
            // would come back faster, and someone measuring the time could learn who has an account.
            userManager.PasswordHasher.HashPassword(new AppUser(), password);
            return false;
        }

        // Stays signed in for 14 days from the last use (see the cookie settings in AddAuth).
        // This also refuses an email that is not confirmed yet (RequireConfirmedEmail), and an
        // account that is locked after too many wrong passwords (see Lockout in AddAuth).
        // A locked account refuses even the right password, and the answer looks like any failure.
        var result = await signInManager.PasswordSignInAsync(
            user, password, isPersistent: true, lockoutOnFailure: true);

        return result.Succeeded;
    }

    public Task SignOutAsync() => signInManager.SignOutAsync();
}
