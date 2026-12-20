using HouseholdTasks.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdTasks.Data.Settings;

public class TimeWindowConfiguration : IEntityTypeConfiguration<TimeWindow>
{
    public void Configure(EntityTypeBuilder<TimeWindow> builder)
    {
        // Stored as readable text ("Main", "Evening"...) and not as a number,
        // so reordering the enum later cannot silently change existing rows.
        builder.Property(t => t.Type).HasConversion<string>().HasMaxLength(30);

        // Each household has at most one window of each type.
        builder.HasIndex(t => new { t.HouseholdId, t.Type }).IsUnique();
    }
}
