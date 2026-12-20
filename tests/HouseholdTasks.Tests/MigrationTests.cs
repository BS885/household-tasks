using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Tests;

// Checks the test setup itself: the real migration ran on the test database,
// and the database accepts data.
[Collection("Postgres")]
public class MigrationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task Migration_is_applied_and_database_accepts_data()
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());

        var applied = await db.Database.GetAppliedMigrationsAsync();
        Assert.Contains(applied, name => name.EndsWith("_InitialCreate"));

        // AllowedEmail has no household filter, so no household is needed to use it.
        db.AllowedEmails.Add(new AllowedEmail { Email = "migration-test@example.com", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        Assert.True(await db.AllowedEmails.AnyAsync(e => e.Email == "migration-test@example.com"));
    }
}
