using HouseholdTasks.Core.Auth;
using HouseholdTasks.Service.Auth;

namespace HouseholdTasks.Tests;

// The Google sign-in rules, without a database or Google: the service runs against fakes in memory.
public class GoogleSignInServiceTests
{
    private readonly FakeAllowedEmails _allowed = new("ok@example.com");
    private readonly FakeExternalAccounts _accounts = new();
    private readonly GoogleSignInService _service;

    public GoogleSignInServiceTests() => _service = new GoogleSignInService(_allowed, _accounts);

    private static GoogleProfile Profile(
        string email = "ok@example.com", bool verified = true, string subject = "g-1", string? name = "Rivka Cohen") =>
        new(subject, email, verified, name);

    [Fact]
    public async Task Approved_new_email_creates_an_account()
    {
        var result = await _service.SignInAsync(Profile());

        Assert.True(result.Succeeded);
        Assert.Single(_accounts.Created);
        Assert.Equal("ok@example.com", _accounts.Created[0].Email);
    }

    [Fact]
    public async Task New_account_gets_a_household_name_from_the_first_name()
    {
        await _service.SignInAsync(Profile(name: "Rivka Cohen"));

        Assert.Equal("הבית של Rivka", _accounts.Created[0].HouseholdName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Missing_name_gives_a_default_household_name(string? name)
    {
        await _service.SignInAsync(Profile(name: name));

        Assert.Equal("הבית שלי", _accounts.Created[0].HouseholdName);
    }

    [Fact]
    public async Task Email_is_normalized_before_the_list_check()
    {
        var result = await _service.SignInAsync(Profile(email: "  OK@Example.com "));

        Assert.True(result.Succeeded);
        Assert.Equal("ok@example.com", _accounts.Created[0].Email);
    }

    [Fact]
    public async Task Email_not_on_the_list_is_refused_and_nothing_is_created()
    {
        var result = await _service.SignInAsync(Profile(email: "stranger@example.com"));

        Assert.False(result.Succeeded);
        Assert.Empty(_accounts.Created);
        Assert.Empty(_accounts.Linked);
    }

    [Fact]
    public async Task Email_that_google_did_not_verify_is_refused()
    {
        var result = await _service.SignInAsync(Profile(verified: false));

        Assert.False(result.Succeeded);
        Assert.Empty(_accounts.Created);
    }

    [Fact]
    public async Task Existing_account_with_the_same_email_gets_google_linked()
    {
        _accounts.UsersByEmail["ok@example.com"] = "user-7";

        var result = await _service.SignInAsync(Profile());

        Assert.Equal("user-7", result.UserId);
        Assert.Equal([("user-7", "g-1")], _accounts.Linked);
        Assert.Empty(_accounts.Created);
    }

    [Fact]
    public async Task Returning_google_user_signs_in_without_linking_again()
    {
        _accounts.UsersByLogin["g-1"] = "user-9";

        var result = await _service.SignInAsync(Profile());

        Assert.Equal("user-9", result.UserId);
        Assert.Empty(_accounts.Linked);
        Assert.Empty(_accounts.Created);
    }

    [Fact]
    public async Task Returning_google_user_removed_from_the_list_is_refused()
    {
        _accounts.UsersByLogin["g-1"] = "user-9";
        _allowed.Emails.Clear();

        var result = await _service.SignInAsync(Profile());

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Email_taken_at_the_same_moment_is_a_plain_failure()
    {
        _accounts.CreateReturnsNull = true;

        var result = await _service.SignInAsync(Profile());

        Assert.False(result.Succeeded);
    }

    private sealed class FakeAllowedEmails(params string[] emails) : IAllowedEmailList
    {
        public HashSet<string> Emails { get; } = [.. emails];

        public Task<bool> ContainsAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
            Task.FromResult(Emails.Contains(normalizedEmail));
    }

    private sealed class FakeExternalAccounts : IExternalAccountStore
    {
        public Dictionary<string, string> UsersByEmail { get; } = [];
        public Dictionary<string, string> UsersByLogin { get; } = [];
        public List<(string UserId, string ProviderKey)> Linked { get; } = [];
        public List<(string Email, string HouseholdName)> Created { get; } = [];
        public bool CreateReturnsNull { get; set; }

        public Task<string?> FindUserIdByLoginAsync(string provider, string providerKey) =>
            Task.FromResult(UsersByLogin.GetValueOrDefault(providerKey));

        public Task<string?> FindUserIdByEmailAsync(string normalizedEmail) =>
            Task.FromResult(UsersByEmail.GetValueOrDefault(normalizedEmail));

        public Task LinkAsync(string userId, string provider, string providerKey)
        {
            Linked.Add((userId, providerKey));
            return Task.CompletedTask;
        }

        public Task<string?> CreateAsync(string normalizedEmail, string provider, string providerKey, string householdName)
        {
            if (CreateReturnsNull)
            {
                return Task.FromResult<string?>(null);
            }

            Created.Add((normalizedEmail, householdName));
            return Task.FromResult<string?>("new-user");
        }
    }
}
