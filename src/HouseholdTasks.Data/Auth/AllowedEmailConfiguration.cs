using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HouseholdTasks.Data.Auth;

public class AllowedEmailConfiguration : IEntityTypeConfiguration<AllowedEmail>
{
    public void Configure(EntityTypeBuilder<AllowedEmail> builder)
    {
        // 320 is the maximum length of an email address by the standard.
        builder.Property(e => e.Email).IsRequired().HasMaxLength(320);

        // The database itself rejects a duplicate, even if the app code has a bug.
        builder.HasIndex(e => e.Email).IsUnique();
    }
}
