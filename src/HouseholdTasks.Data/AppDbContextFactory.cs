using HouseholdTasks.Core.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HouseholdTasks.Data;

// Used only by the dotnet-ef tool when it creates migrations (design time).
// It lets the tool build an AppDbContext without starting the whole web app.
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        // Creating a migration only reads the model and does not connect to the database,
        // so this connection string is a placeholder and holds no secret.
        var builder = new DbContextOptionsBuilder<AppDbContext>();
        builder.ConfigureDatabase("Host=localhost;Database=design_time");

        return new AppDbContext(builder.Options, new NoCurrentHousehold());
    }
}
