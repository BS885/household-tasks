using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdTasks.Data.Auth;

public class HouseholdConfiguration : IEntityTypeConfiguration<Household>
{
    public void Configure(EntityTypeBuilder<Household> builder)
    {
        builder.Property(h => h.Name).IsRequired().HasMaxLength(100);
        builder.Property(h => h.City).IsRequired().HasMaxLength(100);

        // Deleting a household deletes its users and time windows (account deletion, spec 12).
        // Both relationships are defined here only, so they are not duplicated on the other side.
        builder.HasMany(h => h.Users)
            .WithOne(u => u.Household)
            .HasForeignKey(u => u.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(h => h.TimeWindows)
            .WithOne(t => t.Household)
            .HasForeignKey(t => t.HouseholdId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
