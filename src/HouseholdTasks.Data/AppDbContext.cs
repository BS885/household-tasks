using HouseholdTasks.Core.Auth;
using HouseholdTasks.Core.Settings;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HouseholdTasks.Data;

// The connection to the database. EF Core uses it to read and write data
// and to understand which class maps to which table.
// IdentityUserContext adds the Identity tables for users, external logins (Google) and tokens.
// It is used instead of IdentityDbContext because we have no roles: all household members are equal.
public class AppDbContext : IdentityUserContext<AppUser>, IDataProtectionKeyContext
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

    // Encryption keys of the sign-in cookie. System-wide, so no household filter.
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Read by the query filters below. Because it is a property of the DbContext instance,
    // EF reads it again for every query instead of freezing one value into the model.
    private int? CurrentHouseholdId => _currentHousehold.HouseholdId;

    private bool _writeGuardEnabled = true;

    // For system code that must write across households, such as creating a new account.
    // The guard is off only until the returned object is disposed, so use it in a "using".
    public IDisposable DisableHouseholdWriteGuard()
    {
        _writeGuardEnabled = false;
        return new GuardRestorer(this);
    }

    // Every save goes through one of these two methods (SaveChanges and SaveChangesAsync call them),
    // so the check cannot be skipped by choosing a different overload.
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CheckHouseholdWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CheckHouseholdWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void CheckHouseholdWrites()
    {
        if (_writeGuardEnabled)
        {
            HouseholdWriteGuard.Check(ChangeTracker, CurrentHouseholdId);
        }
    }

    private sealed class GuardRestorer(AppDbContext context) : IDisposable
    {
        public void Dispose() => context._writeGuardEnabled = true;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Must come first: it defines the Identity tables. Without it they are not set up.
        base.OnModelCreating(modelBuilder);

        // Identity names its tables AspNetUsers, AspNetUserClaims and so on, and the snake_case
        // convention does not rename a name that is set explicitly. Rename them (and the two
        // user indexes) so every table looks the same.
        modelBuilder.Entity<AppUser>(user =>
        {
            user.ToTable("users");
            user.HasIndex(u => u.NormalizedEmail).HasDatabaseName("ix_users_normalized_email");
            user.HasIndex(u => u.NormalizedUserName).HasDatabaseName("ix_users_normalized_user_name").IsUnique();
        });
        modelBuilder.Entity<IdentityUserClaim<string>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<string>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<string>>().ToTable("user_tokens");

        // Finds and applies every IEntityTypeConfiguration class in this project,
        // so a new entity only needs its own configuration file.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Every query is limited to the current household (spec 12).
        // With no household (null) nothing matches, so a query returns no rows (fail closed).
        // Code that really needs all households must say so with IgnoreQueryFilters().
        // AllowedEmail is not filtered: it is a global list and belongs to no household.
        // AppUser is not filtered either: at sign-in the household is not known yet.
        modelBuilder.Entity<Household>().HasQueryFilter(h => h.Id == CurrentHouseholdId);
        modelBuilder.Entity<UserProfile>().HasQueryFilter(u => u.HouseholdId == CurrentHouseholdId);
        modelBuilder.Entity<TimeWindow>().HasQueryFilter(t => t.HouseholdId == CurrentHouseholdId);
    }
}
