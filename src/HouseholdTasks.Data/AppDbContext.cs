using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data;

// The connection to the database. EF Core uses it to read and write data
// and to understand which class maps to which table.
public class AppDbContext : DbContext
{
    private readonly ICurrentHousehold _currentHousehold;

    // The options (database type, connection string, naming style) and the current household
    // come from outside through dependency injection, so the same class works in dev,
    // tests and production.
    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentHousehold currentHousehold)
        : base(options)
    {
        _currentHousehold = currentHousehold;
    }

    // Each DbSet becomes a table.
    public DbSet<AllowedEmail> AllowedEmails => Set<AllowedEmail>();
    public DbSet<Household> Households => Set<Household>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<TimeWindow> TimeWindows => Set<TimeWindow>();

    // Read by the query filters below. Because it is a property of the DbContext instance,
    // EF reads it again for every query instead of freezing one value into the model.
    private int? CurrentHouseholdId => _currentHousehold.HouseholdId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Finds and applies every IEntityTypeConfiguration class in this project,
        // so a new entity only needs its own configuration file.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Every query is limited to the current household (spec 12).
        // With no household (null) nothing matches, so a query returns no rows (fail closed).
        // Code that really needs all households must say so with IgnoreQueryFilters().
        // AllowedEmail is not filtered: it is a global list and belongs to no household.
        modelBuilder.Entity<Household>().HasQueryFilter(h => h.Id == CurrentHouseholdId);
        modelBuilder.Entity<UserProfile>().HasQueryFilter(u => u.HouseholdId == CurrentHouseholdId);
        modelBuilder.Entity<TimeWindow>().HasQueryFilter(t => t.HouseholdId == CurrentHouseholdId);
    }
}
