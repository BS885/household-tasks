using Microsoft.AspNetCore.Identity;

namespace HouseholdTasks.Data.Auth;

// The signed-in user of ASP.NET Core Identity: email, password hash, email confirmation, lockout.
// It lives in Data so that Core stays free of Identity. UserProfile (Core) points to it by id.
// It is empty for now, but a custom type lets us add fields later without changing the user
// type across the whole code base.
public class AppUser : IdentityUser
{
}
