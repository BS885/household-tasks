using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data;

// The connection to the database. EF Core uses it to read and write data
// and to understand which class maps to which table.
public class AppDbContext : DbContext
{
    // The options (database type, connection string, naming style) come from outside
    // through dependency injection, so the same class works in dev, tests and production.
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Each DbSet becomes a table.
    public DbSet<AllowedEmail> AllowedEmails => Set<AllowedEmail>();
    public DbSet<Household> Households => Set<Household>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<TimeWindow> TimeWindows => Set<TimeWindow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Finds and applies every IEntityTypeConfiguration class in this project,
        // so a new entity only needs its own configuration file.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
