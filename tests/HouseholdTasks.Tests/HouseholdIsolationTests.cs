using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using HouseholdTasks.Data.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// Proves the household query filters (spec 12): a household never sees another one's data.
[Collection("Postgres")]
public class HouseholdIsolationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Household_A_sees_only_its_own_data()
    {
        var a = await SeedHouseholdAsync();
        await SeedHouseholdAsync(); // another household that A must not see

        await AssertSeesOnlyOwnDataAsync(a);
    }

    [Fact]
    public async Task Household_B_sees_only_its_own_data()
    {
        await SeedHouseholdAsync(); // another household that B must not see
        var b = await SeedHouseholdAsync();

        await AssertSeesOnlyOwnDataAsync(b);
    }

    [Fact]
    public async Task With_no_active_household_queries_return_nothing()
    {
        await SeedHouseholdAsync();

        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());

        Assert.Empty(await db.Households.ToListAsync());
        Assert.Empty(await db.UserProfiles.ToListAsync());
        Assert.Empty(await db.TimeWindows.ToListAsync());
    }

    [Fact]
    public async Task IgnoreQueryFilters_shows_other_households_so_the_filter_is_what_hides_them()
    {
        var a = await SeedHouseholdAsync();
        var b = await SeedHouseholdAsync();
        var ids = new[] { a.Id, b.Id };

        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));

        // The data of B exists in the database. Only the filter hides it from A.
        Assert.Equal(2, await db.Households.IgnoreQueryFilters().CountAsync(h => ids.Contains(h.Id)));
        Assert.Equal(2, await db.UserProfiles.IgnoreQueryFilters().CountAsync(u => ids.Contains(u.HouseholdId)));
        Assert.Equal(2, await db.TimeWindows.IgnoreQueryFilters().CountAsync(t => ids.Contains(t.HouseholdId)));
    }

    // Acts as the given household and checks that exactly its own row is visible in each table.
    private async Task AssertSeesOnlyOwnDataAsync(Household own)
    {
        await using var db = postgres.CreateDbContext(new FixedHousehold(own.Id));

        var households = await db.Households.ToListAsync();
        var users = await db.UserProfiles.ToListAsync();
        var windows = await db.TimeWindows.ToListAsync();

        Assert.Equal(own.Id, Assert.Single(households).Id);
        Assert.Equal(own.Id, Assert.Single(users).HouseholdId);
        Assert.Equal(own.Id, Assert.Single(windows).HouseholdId);
    }

    // Creates a household with one user and one time window. Names are unique (Guid),
    // because the test database is shared between tests and emails must be unique.
    // The profile points to an Identity user, so the user is created first (it gets its own id).
    // It saves with no active household: the filters apply to reading, not to writing.
    private async Task<Household> SeedHouseholdAsync()
    {
        var tag = Guid.NewGuid().ToString("N");
        var email = $"{tag}@example.com";
        var user = new AppUser { UserName = email, Email = email };
        var household = new Household
        {
            Name = $"home-{tag}",
            City = "test-city",
            CreatedAt = DateTime.UtcNow,
            Users = { new UserProfile { Email = email, IdentityUserId = user.Id, CreatedAt = DateTime.UtcNow } },
            TimeWindows =
            {
                new TimeWindow { Type = TimeWindowType.Main, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(19, 0) }
            }
        };

        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        db.Users.Add(user);
        db.Households.Add(household);
        await db.SaveChangesAsync();

        return household;
    }

    // Pretends to be a specific household.
    private sealed class FixedHousehold(int householdId) : ICurrentHousehold
    {
        public int? HouseholdId => householdId;
    }
}
