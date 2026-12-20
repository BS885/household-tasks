using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdTasks.Data.Auth;

public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        builder.Property(u => u.Email).IsRequired().HasMaxLength(320);

        // One email address belongs to one profile only.
        builder.HasIndex(u => u.Email).IsUnique();
    }
}
