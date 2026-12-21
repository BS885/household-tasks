using System.Globalization;
using System.Security.Claims;
using HouseholdTasks.Core.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HouseholdTasks.Data.Auth;

/// <summary>
/// Builds the sign-in cookie contents. On top of the standard Identity claims,
/// it adds the household_id claim so every later request knows the user's household.
/// </summary>
public class HouseholdClaimsPrincipalFactory : UserClaimsPrincipalFactory<AppUser>
{
    private readonly AppDbContext _db;

    public HouseholdClaimsPrincipalFactory(
        UserManager<AppUser> userManager,
        IOptions<IdentityOptions> options,
        AppDbContext db)
        : base(userManager, options)
    {
        _db = db;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        // At sign-in there is no current household yet, so the query filter would hide
        // everything. We look up only this user's own profile, so ignoring it is safe.
        var householdId = await _db.UserProfiles
            .IgnoreQueryFilters()
            .Where(p => p.IdentityUserId == user.Id)
            .Select(p => (int?)p.HouseholdId)
            .FirstOrDefaultAsync();

        if (householdId is not null)
        {
            identity.AddClaim(new Claim(
                HouseholdClaimTypes.HouseholdId,
                householdId.Value.ToString(CultureInfo.InvariantCulture)));
        }

        return identity;
    }
}
