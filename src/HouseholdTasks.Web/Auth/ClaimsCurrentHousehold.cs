using System.Globalization;
using HouseholdTasks.Core.Auth;

namespace HouseholdTasks.Web.Auth;

/// <summary>
/// Reads the current household from the signed-in user's cookie claims.
/// Fails closed: on any anomaly it returns null, and the query filters then return no rows.
/// </summary>
public class ClaimsCurrentHousehold : ICurrentHousehold
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClaimsCurrentHousehold(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? HouseholdId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated != true)
            {
                return null;
            }

            var value = user.FindFirst(HouseholdClaimTypes.HouseholdId)?.Value;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id))
            {
                return null;
            }

            return id > 0 ? id : null;
        }
    }
}
