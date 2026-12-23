using HouseholdTasks.Data;
using HouseholdTasks.Data.Auth;
using HouseholdTasks.Data.Notifications;
using HouseholdTasks.Web.Auth;
using HouseholdTasks.Web.RateLimiting;
using HouseholdTasks.Web.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// Fail fast: a missing connection string is found when the app starts, not on the first request.
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "Connection string 'Default' is missing. Set ConnectionStrings__Default.");

builder.Services.AddData(connectionString);

// Identity, plus the current household taken from the sign-in cookie.
// Auth:SecureCookies defaults to true (safe). Only local Docker, which has no HTTPS, turns it off.
var secureCookies = builder.Configuration.GetValue("Auth:SecureCookies", true);
builder.Services.AddAuth(
    secureCookies,
    builder.Configuration["App:PublicBaseUrl"]
        ?? throw new InvalidOperationException("App:PublicBaseUrl is missing. Set App__PublicBaseUrl."),
    // Optional: without them Google sign-in is simply not available.
    builder.Configuration["Authentication:Google:ClientId"],
    builder.Configuration["Authentication:Google:ClientSecret"]);

// The anti-CSRF token options. The check itself is the filter added to AddControllersWithViews below.
builder.Services.AddCsrfProtection(secureCookies);

// Enums travel in JSON as their names ("Main", "SaturdayNight"), not as numbers.
// Every request that changes data (POST, PUT, PATCH, DELETE) must carry the anti-CSRF token.
// Requests that only read (GET, HEAD, OPTIONS, TRACE) are not checked. A new endpoint is
// protected automatically, so nobody can forget it.
// AddControllersWithViews and not AddControllers: the anti-CSRF filter below needs a service that only
// the first one registers. We still serve only JSON, there are no Razor pages.
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// The household settings: the service and its store.
builder.Services.AddSettings();

// Limits on sign-in, sign-up and the actions that send email. The values come from configuration.
builder.Services.AddRateLimiting(
    builder.Configuration.GetSection("RateLimiting").Get<RateLimitOptions>() ?? new RateLimitOptions());

// Email goes through IEmailSender. Locally the server is Mailpit; production settings come in step 8.
builder.Services.AddEmail(
    builder.Configuration.GetSection("Email:Smtp").Get<SmtpOptions>() ?? new SmtpOptions());

// Lets one central handler turn any unexpected exception into a generic 500 answer.
builder.Services.AddProblemDetails();

var app = builder.Build();

// First in the pipeline, so it catches errors from everything after it.
// The client gets a generic 500 and never sees the internal error message.
app.UseExceptionHandler();

// Before authentication, so a flood of requests is stopped as early as possible.
app.UseRateLimiter();

// Applies database migrations on startup, only when explicitly switched on (off by default).
// The flag is checked first, so when it is off the app never touches the database here.
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();

    // The first approved emails come from configuration (ALLOWED_EMAILS in .env).
    // We log only how many were added, never the addresses themselves.
    var added = await AllowedEmailSeeder.SeedAsync(db, app.Configuration["Auth:AllowedEmails"]);
    app.Logger.LogInformation("Seeded {Count} new allowed email(s)", added);
}

// Order matters: first find out who the user is (cookie), then check what they may do.
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Text("תקין", "text/plain; charset=utf-8"));
app.MapControllers();

// הגשת ה-React שנבנה לתוך wwwroot (ב-image). כל נתיב אחר חוזר ל-index.html
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();

// נחשף לטסטים (WebApplicationFactory)
public partial class Program;
