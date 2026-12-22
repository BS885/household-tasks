using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using HouseholdTasks.Data;
using HouseholdTasks.Data.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// The write-side protection: a signed-in household cannot save a change that touches another one.
// The "other household" rows are loaded with IgnoreQueryFilters on purpose: that simulates a mistake
// in the code, and the guard in SaveChanges must be the thing that stops it.
[Collection("Postgres")]
public class HouseholdWriteGuardTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Changing_and_adding_rows_in_my_own_household_is_allowed()
    {
        var (a, _) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));

        var window = await db.TimeWindows.SingleAsync();
        window.EndTime = new TimeOnly(20, 0);
        db.TimeWindows.Add(new TimeWindow { HouseholdId = a.Id, Type = TimeWindowType.Evening, StartTime = new TimeOnly(21, 0), EndTime = new TimeOnly(22, 0) });
        (await db.Households.SingleAsync()).City = "changed";

        await db.SaveChangesAsync();

        await using var check = postgres.CreateDbContext(new FixedHousehold(a.Id));
        Assert.Equal(2, await check.TimeWindows.CountAsync());
    }

    [Fact]
    public async Task Adding_a_row_to_another_household_is_blocked_and_nothing_is_saved()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        db.TimeWindows.Add(new TimeWindow { HouseholdId = b.Id, Type = TimeWindowType.Evening, StartTime = new TimeOnly(21, 0), EndTime = new TimeOnly(22, 0) });

        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());

        await using var check = postgres.CreateDbContext(new FixedHousehold(b.Id));
        Assert.Equal(1, await check.TimeWindows.CountAsync()); // B still has only its own window
    }

    [Fact]
    public async Task Changing_a_row_of_another_household_is_blocked()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        var windowOfB = await db.TimeWindows.IgnoreQueryFilters().SingleAsync(t => t.HouseholdId == b.Id);
        windowOfB.EndTime = new TimeOnly(23, 0);

        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Deleting_a_row_of_another_household_is_blocked()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        db.TimeWindows.Remove(await db.TimeWindows.IgnoreQueryFilters().SingleAsync(t => t.HouseholdId == b.Id));

        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Moving_my_row_to_another_household_is_blocked()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        (await db.TimeWindows.SingleAsync()).HouseholdId = b.Id;

        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Pulling_a_row_of_another_household_into_mine_is_blocked()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        (await db.TimeWindows.IgnoreQueryFilters().SingleAsync(t => t.HouseholdId == b.Id)).HouseholdId = a.Id;

        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Changing_another_household_itself_is_blocked_and_so_is_creating_a_new_one()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();

        await using (var db = postgres.CreateDbContext(new FixedHousehold(a.Id)))
        {
            (await db.Households.IgnoreQueryFilters().SingleAsync(h => h.Id == b.Id)).City = "hijacked";
            await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
        }

        await using (var db = postgres.CreateDbContext(new FixedHousehold(a.Id)))
        {
            db.Households.Add(new Household { Name = "new", City = "x", CreatedAt = DateTime.UtcNow });
            await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task The_synchronous_save_is_guarded_too()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));
        db.TimeWindows.IgnoreQueryFilters().Single(t => t.HouseholdId == b.Id).EndTime = new TimeOnly(23, 0);

        Assert.Throws<HouseholdBoundaryException>(() => db.SaveChanges());
    }

    [Fact]
    public async Task System_code_with_no_household_can_still_write()
    {
        var (_, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        db.TimeWindows.Add(new TimeWindow { HouseholdId = b.Id, Type = TimeWindowType.Evening, StartTime = new TimeOnly(21, 0), EndTime = new TimeOnly(22, 0) });

        await db.SaveChangesAsync(); // sign-up and seeding work like this
    }

    [Fact]
    public async Task The_guard_can_be_switched_off_only_for_the_length_of_a_using_block()
    {
        var (a, b) = await SeedTwoHouseholdsAsync();
        await using var db = postgres.CreateDbContext(new FixedHousehold(a.Id));

        using (db.DisableHouseholdWriteGuard())
        {
            db.TimeWindows.Add(new TimeWindow { HouseholdId = b.Id, Type = TimeWindowType.Evening, StartTime = new TimeOnly(21, 0), EndTime = new TimeOnly(22, 0) });
            await db.SaveChangesAsync(); // allowed inside the block
        }

        db.TimeWindows.Add(new TimeWindow { HouseholdId = b.Id, Type = TimeWindowType.FridayAndHolidayEve, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 0) });
        await Assert.ThrowsAsync<HouseholdBoundaryException>(() => db.SaveChangesAsync()); // guarded again
    }

    // Two households, each with one user and one Main time window.
    private async Task<(Household A, Household B)> SeedTwoHouseholdsAsync() =>
        (await SeedHouseholdAsync(), await SeedHouseholdAsync());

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
            TimeWindows = { new TimeWindow { Type = TimeWindowType.Main, StartTime = new TimeOnly(16, 0), EndTime = new TimeOnly(19, 0) } }
        };

        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        db.Users.Add(user);
        db.Households.Add(household);
        await db.SaveChangesAsync();
        return household;
    }
}
