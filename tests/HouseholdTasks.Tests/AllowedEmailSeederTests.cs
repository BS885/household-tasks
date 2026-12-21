using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// The approved-emails seeder: normalizes, skips blanks and duplicates, and is safe to run twice.
// The database is shared by all tests, so each test uses its own unique addresses.
[Collection("Postgres")]
public class AllowedEmailSeederTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Seeds_normalized_addresses_and_skips_blanks_and_duplicates()
    {
        var tag = Guid.NewGuid().ToString("N");
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());

        var added = await AllowedEmailSeeder.SeedAsync(
            db, $" A-{tag}@Example.com ,, a-{tag}@example.com, b-{tag}@example.com ");

        Assert.Equal(2, added);
        Assert.True(await db.AllowedEmails.AnyAsync(e => e.Email == $"a-{tag}@example.com"));
        Assert.True(await db.AllowedEmails.AnyAsync(e => e.Email == $"b-{tag}@example.com"));
    }

    [Fact]
    public async Task Running_twice_does_not_add_again()
    {
        var tag = Guid.NewGuid().ToString("N");
        var list = $"c-{tag}@example.com";
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());

        Assert.Equal(1, await AllowedEmailSeeder.SeedAsync(db, list));
        Assert.Equal(0, await AllowedEmailSeeder.SeedAsync(db, list));
        Assert.Equal(1, await db.AllowedEmails.CountAsync(e => e.Email == list));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  , ,")]
    public async Task Empty_input_adds_nothing(string? input)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());

        Assert.Equal(0, await AllowedEmailSeeder.SeedAsync(db, input));
    }
}
