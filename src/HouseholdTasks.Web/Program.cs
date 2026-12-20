var builder = WebApplication.CreateBuilder(args);

var app = builder.Build();

app.MapGet("/health", () => Results.Text("תקין", "text/plain; charset=utf-8"));

// הגשת ה-React שנבנה לתוך wwwroot (ב-image). כל נתיב אחר חוזר ל-index.html
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapFallbackToFile("index.html");

app.Run();

// נחשף לטסטים (WebApplicationFactory)
public partial class Program;
