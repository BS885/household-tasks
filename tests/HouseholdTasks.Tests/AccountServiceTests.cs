using HouseholdTasks.Core.Auth;
using HouseholdTasks.Service.Auth;

namespace HouseholdTasks.Tests;

// The export and deletion rules, without a database: the service runs against a fake store in memory.
public class AccountServiceTests
{
    private const string UserId = "user-1";
    private const string Email = "owner@example.com";
    private const string Password = "correct-horse-battery";

    private readonly FakeAccountDataStore _store = new();
    private readonly AccountService _service;

    public AccountServiceTests() => _service = new AccountService(_store);

    [Fact]
    public async Task Export_returns_what_the_store_has()
    {
        var result = await _service.ExportAsync(UserId);

        Assert.Same(_store.Export, result);
    }

    [Fact]
    public async Task Export_without_an_account_is_null()
    {
        _store.Summary = null;
        _store.Export = null;

        Assert.Null(await _service.ExportAsync(UserId));
    }

    [Fact]
    public async Task Delete_with_the_right_email_and_password_deletes_once()
    {
        var result = await _service.DeleteAsync(UserId, Email, Password);

        Assert.True(result.Succeeded);
        Assert.Equal(1, _store.DeleteCalls);
    }

    [Theory]
    [InlineData("OWNER@example.com")]
    [InlineData("  owner@example.com  ")]
    public async Task Capitals_and_spaces_in_the_confirmation_email_do_not_matter(string typed)
    {
        var result = await _service.DeleteAsync(UserId, typed, Password);

        Assert.True(result.Succeeded);
    }

    [Theory]
    [InlineData("someone-else@example.com")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Wrong_confirmation_email_deletes_nothing_and_does_not_touch_the_password_lock(string? typed)
    {
        var result = await _service.DeleteAsync(UserId, typed, Password);

        Assert.Equal(["ConfirmationEmailMismatch"], result.Errors);
        Assert.Equal(0, _store.DeleteCalls);
        Assert.Equal(0, _store.VerifyCalls); // a typo in the email must not count as a wrong password
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task An_account_with_a_password_needs_it(string? password)
    {
        var result = await _service.DeleteAsync(UserId, Email, password);

        Assert.Equal(["PasswordRequired"], result.Errors);
        Assert.Equal(0, _store.DeleteCalls);
        Assert.Equal(0, _store.VerifyCalls);
    }

    [Fact]
    public async Task Wrong_password_deletes_nothing()
    {
        var result = await _service.DeleteAsync(UserId, Email, "wrong-password-123");

        Assert.Equal(["PasswordIncorrect"], result.Errors);
        Assert.Equal(0, _store.DeleteCalls);
        Assert.Equal(1, _store.VerifyCalls);
    }

    [Fact]
    public async Task A_google_only_account_needs_only_the_email()
    {
        _store.Summary = new AccountSummary(Email, HasPassword: false);

        var result = await _service.DeleteAsync(UserId, Email, password: null);

        Assert.True(result.Succeeded);
        Assert.Equal(1, _store.DeleteCalls);
        Assert.Equal(0, _store.VerifyCalls);
    }

    [Fact]
    public async Task Unknown_account_is_not_found_and_nothing_is_deleted()
    {
        _store.Summary = null;

        var result = await _service.DeleteAsync(UserId, Email, Password);

        Assert.Equal(["AccountNotFound"], result.Errors);
        Assert.Equal(0, _store.DeleteCalls);
    }

    [Fact]
    public async Task When_the_store_had_nothing_to_delete_the_answer_is_not_found()
    {
        _store.DeleteResult = false;

        var result = await _service.DeleteAsync(UserId, Email, Password);

        Assert.Equal(["AccountNotFound"], result.Errors);
    }

    private sealed class FakeAccountDataStore : IAccountDataStore
    {
        public AccountSummary? Summary { get; set; } = new(Email, HasPassword: true);

        public AccountExport? Export { get; set; } = new(
            DateTime.UtcNow,
            new ExportedAccount(Email, DateTime.UtcNow, ["Password"]),
            new ExportedHousehold("Cohen family", "Jerusalem", DateTime.UtcNow),
            []);

        public bool DeleteResult { get; set; } = true;
        public int DeleteCalls { get; private set; }
        public int VerifyCalls { get; private set; }

        public Task<AccountSummary?> GetSummaryAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Summary);

        public Task<AccountExport?> GetExportAsync(string userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Export);

        public Task<bool> VerifyPasswordAsync(string userId, string password)
        {
            VerifyCalls++;
            return Task.FromResult(password == Password);
        }

        public Task<bool> DeleteAsync(string userId, CancellationToken cancellationToken = default)
        {
            DeleteCalls++;
            return Task.FromResult(DeleteResult);
        }
    }
}
