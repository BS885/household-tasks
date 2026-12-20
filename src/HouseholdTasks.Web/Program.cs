using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Fail fast: a missing connection string is found when the app starts, not on the first request.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Connection string 'Default' is missing. Set ConnectionStrings__Default.");

builder.Services.AddData(connectionString);

// Temporary: no household is active yet. Replaced by the real one (from the sign-in cookie) in 2.4.
builder.Services.AddScoped<ICurrentHousehold, NoCurrentHousehold>();

var app = builder.Build();

// Applies database migrations on startup, only when explicitly switched on (off by default).
// The flag is checked first, so when it is off the app never touches the database here.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.MapGet("/health", () => Results.Text("תקין", "text/plain; charset=utf-8"));

// הגשת ה-React שנבנה לתוך wwwroot (ב-image). כל נתיב אחר חוזר ל-index.html
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();

// נחשף לטסטים (WebApplicationFactory)
public partial class Program;
