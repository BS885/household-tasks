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

        // The profile points to its Identity user: one user, one profile.
        // The profile is the dependent side, so deleting the user deletes the profile.
        builder.Property(u => u.IdentityUserId).IsRequired();
        builder.HasIndex(u => u.IdentityUserId).IsUnique();
        builder.HasOne<AppUser>()
            .WithOne()
            .HasForeignKey<UserProfile>(u => u.IdentityUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
