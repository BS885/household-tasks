using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using HouseholdTasks.Core.Auth;
using HouseholdTasks.Data.Auth;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HouseholdTasks.Tests;

// Export and deletion of the account through real HTTP requests and a real cookie, on a real Postgres.
// (An account that signs in only with Google cannot be signed in here without Google itself. Its rules are
// covered by AccountServiceTests and AccountDataStoreTests.)
[Collection("Postgres")]
public class AccountEndpointsTests(PostgresFixture postgres) : IDisposable
{
    private const string Password = "correct-horse-battery";
    private const string CookieName = ".AspNetCore.Identity.Application";

    private readonly RegistrationWebApplicationFactory _factory = new(postgres.ConnectionString);

    public void Dispose() => _factory.Dispose();

    private sealed record SignedIn(string Email, string UserId, HttpClient Client, string Cookie);

    // Makes a confirmed account (the same code as sign-up) and signs it in through the real login endpoint.
    private async Task<SignedIn> SignInNewAccountAsync(string householdName = "Cohens")
    {
        var email = $"user-{Guid.NewGuid():N}@example.com";
        string userId;
        using (var scope = _factory.Services.CreateScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<IAccountCreator>()
                .CreateAsync(email, Password, householdName);
            userId = created.UserId!;
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByIdAsync(userId))!;
            user.EmailConfirmed = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }

        var client = _factory.CreateCsrfClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        Assert.Equal(HttpStatusCode.NoContent, login.StatusCode);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(CookieName)).Split(';')[0];
        return new SignedIn(email, userId, client, cookie);
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string? confirmEmail, string? password) =>
        client.PostAsJsonAsync("/api/account/delete", new { confirmEmail, password });

    private async Task<bool> UserExistsAsync(string userId)
    {
        await using var db = postgres.CreateDbContext(new NoCurrentHousehold());
        return await db.Users.AnyAsync(u => u.Id == userId);
    }

    private static async Task<string> ErrorCodesAsync(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var codes = body.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray();
        return string.Join(",", codes.Select(c => c.GetString()).Order());
    }

    [Fact]
    public async Task Both_endpoints_refuse_a_visitor_who_is_not_signed_in()
    {
        var client = _factory.CreateCsrfClient();

        var export = await client.GetAsync("/api/account/export");
        var delete = await DeleteAsync(client, "a@example.com", Password);

        Assert.Equal(HttpStatusCode.Unauthorized, export.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task Export_is_a_json_file_with_the_data_of_the_signed_in_household_only()
    {
        var mine = await SignInNewAccountAsync("My house");
        var other = await SignInNewAccountAsync("Other house");

        var response = await mine.Client.GetAsync("/api/account/export");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("household-tasks-export-", response.Content.Headers.ContentDisposition!.FileName);
        Assert.Contains("no-store", response.Headers.CacheControl!.ToString());

        var text = await response.Content.ReadAsStringAsync();
        using var body = JsonDocument.Parse(text);
        Assert.Equal(mine.Email, body.RootElement.GetProperty("account").GetProperty("email").GetString());
        Assert.Equal("Password", body.RootElement.GetProperty("account").GetProperty("signInMethods")[0].GetString());
        Assert.Equal("My house", body.RootElement.GetProperty("household").GetProperty("name").GetString());
        Assert.Equal(4, body.RootElement.GetProperty("timeWindows").GetArrayLength());
        Assert.DoesNotContain(other.Email, text);
        Assert.DoesNotContain("passwordHash", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Password, text);
    }

    [Fact]
    public async Task Delete_without_the_anti_csrf_token_is_refused_and_the_account_stays()
    {
        var account = await SignInNewAccountAsync();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/account/delete")
        {
            Content = JsonContent.Create(new { confirmEmail = account.Email, password = Password })
        };
        request.Options.Set(CsrfHandler.SkipCsrf, true);

        var response = await account.Client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await UserExistsAsync(account.UserId));
    }

    [Fact]
    public async Task Delete_with_a_different_email_is_refused_with_a_code_and_the_account_stays()
    {
        var account = await SignInNewAccountAsync();

        var response = await DeleteAsync(account.Client, "someone-else@example.com", Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("ConfirmationEmailMismatch", await ErrorCodesAsync(response, "ConfirmEmail"));
        Assert.True(await UserExistsAsync(account.UserId));
    }

    [Fact]
    public async Task Delete_needs_the_password_and_the_right_one()
    {
        var account = await SignInNewAccountAsync();

        var missing = await DeleteAsync(account.Client, account.Email, null);
        var wrong = await DeleteAsync(account.Client, account.Email, "wrong-password-123");

        Assert.Equal("PasswordRequired", await ErrorCodesAsync(missing, "Password"));
        Assert.Equal("PasswordIncorrect", await ErrorCodesAsync(wrong, "Password"));
        Assert.True(await UserExistsAsync(account.UserId));
    }

    [Fact]
    public async Task Delete_with_an_empty_email_is_a_plain_input_error()
    {
        var account = await SignInNewAccountAsync();

        var response = await DeleteAsync(account.Client, "", Password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("EmailInvalid", await ErrorCodesAsync(response, "ConfirmEmail"));
    }

    [Fact]
    public async Task Wrong_passwords_on_delete_lock_the_account_for_sign_in_too()
    {
        var account = await SignInNewAccountAsync();

        for (var i = 0; i < 5; i++)
        {
            await DeleteAsync(account.Client, account.Email, "wrong-password-123");
        }

        // Even the right password is refused now, both for deleting and for a new sign-in.
        var delete = await DeleteAsync(account.Client, account.Email, Password);
        var login = await _factory.CreateCsrfClient().PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = Password });
        Assert.Equal("PasswordIncorrect", await ErrorCodesAsync(delete, "Password"));
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.True(await UserExistsAsync(account.UserId));
    }

    [Fact]
    public async Task Delete_removes_the_account_signs_out_and_leaves_other_accounts_alone()
    {
        var doomed = await SignInNewAccountAsync();
        var bystander = await SignInNewAccountAsync("Bystander house");

        // The old cookie works before the deletion, and a copy of it is used after, from a client with no cookie jar.
        Assert.Equal(HttpStatusCode.OK, (await doomed.Client.GetAsync("/api/auth/me")).StatusCode);

        var response = await DeleteAsync(doomed.Client, $"  {doomed.Email.ToUpperInvariant()} ", Password);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await UserExistsAsync(doomed.UserId));
        Assert.Equal(HttpStatusCode.Unauthorized, (await doomed.Client.GetAsync("/api/auth/me")).StatusCode);

        var oldCookie = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        oldCookie.Headers.Add("Cookie", doomed.Cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().SendAsync(oldCookie)).StatusCode);

        var login = await _factory.CreateCsrfClient().PostAsJsonAsync("/api/auth/login", new { email = doomed.Email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        // The other household still works and still has its name.
        Assert.True(await UserExistsAsync(bystander.UserId));
        var me = await bystander.Client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        Assert.Contains("Bystander house", await me.Content.ReadAsStringAsync());
    }
}
