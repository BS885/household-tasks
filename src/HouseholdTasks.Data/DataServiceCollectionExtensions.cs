using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Data;

public static class DataServiceCollectionExtensions
{
    // Registers the database in dependency injection.
    // Web and Worker call this, so Service never has to reference Data directly.
    public static IServiceCollection AddData(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<AppDbContext>(options => options.ConfigureDatabase(connectionString));

        return services;
    }

    // The database settings in one place. The running app and the migrations tool
    // both use it, so they can never disagree (for example about snake_case names).
    internal static DbContextOptionsBuilder ConfigureDatabase(
        this DbContextOptionsBuilder options, string connectionString)
    {
        return options
            .UseNpgsql(connectionString)
            // C# uses PascalCase, Postgres uses snake_case (allowed_emails, household_id).
            .UseSnakeCaseNamingConvention();
    }
}
