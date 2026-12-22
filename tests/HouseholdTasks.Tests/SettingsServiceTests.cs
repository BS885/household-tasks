using HouseholdTasks.Core.Settings;
using HouseholdTasks.Service.Settings;

namespace HouseholdTasks.Tests;

// The settings rules, without a database: the service runs against a fake store in memory.
public class SettingsServiceTests
{
    private readonly FakeSettingsStore _store = new();
    private readonly SettingsService _service;

    public SettingsServiceTests() => _service = new SettingsService(_store);

    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);

    private static TimeWindowSetting Window(TimeWindowType type, TimeOnly? start, TimeOnly? end) =>
        new(type, start, end);

    private static HouseholdSettings Settings(
        string name = "Cohen family", string city = "Jerusalem", params TimeWindowSetting[] windows) =>
        new(name, city, windows);

    [Fact]
    public async Task Valid_settings_are_saved_once()
    {
        var settings = Settings(windows:
        [
            Window(TimeWindowType.Main, At(8), At(20)),
            Window(TimeWindowType.SaturdayNight, null, At(23))
        ]);

        var result = await _service.SaveAsync(settings);

        Assert.True(result.Succeeded);
        Assert.Equal(1, _store.SaveCalls);
        Assert.Equal(settings.TimeWindows, _store.Saved!.TimeWindows);
    }

    [Fact]
    public async Task Name_and_city_are_trimmed_before_saving()
    {
        var result = await _service.SaveAsync(Settings("  Cohen family  ", "  Jerusalem "));

        Assert.True(result.Succeeded);
        Assert.Equal("Cohen family", _store.Saved!.Name);
        Assert.Equal("Jerusalem", _store.Saved.City);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_name_is_refused(string name)
    {
        var result = await _service.SaveAsync(Settings(name));

        Assert.Equal(["HouseholdNameRequired"], result.Errors);
    }

    [Fact]
    public async Task Name_of_100_characters_is_accepted_and_101_is_not()
    {
        var accepted = await _service.SaveAsync(Settings(new string('a', 100)));
        var refused = await _service.SaveAsync(Settings(new string('a', 101)));

        Assert.True(accepted.Succeeded);
        Assert.Equal(["HouseholdNameTooLong"], refused.Errors);
    }

    [Fact]
    public async Task City_may_be_empty_but_not_longer_than_100_characters()
    {
        var empty = await _service.SaveAsync(Settings(city: ""));
        var tooLong = await _service.SaveAsync(Settings(city: new string('a', 101)));

        Assert.True(empty.Succeeded);
        Assert.Equal(["CityTooLong"], tooLong.Errors);
    }

    [Fact]
    public async Task A_window_that_was_never_set_is_accepted()
    {
        var result = await _service.SaveAsync(Settings(windows: Window(TimeWindowType.Evening, null, null)));

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task A_window_with_only_a_start_needs_an_end()
    {
        var result = await _service.SaveAsync(Settings(windows: Window(TimeWindowType.Main, At(8), null)));

        Assert.Equal(["WindowEndRequired"], result.Errors);
    }

    [Fact]
    public async Task A_window_with_only_an_end_needs_a_start()
    {
        var result = await _service.SaveAsync(Settings(windows: Window(TimeWindowType.Main, null, At(20))));

        Assert.Equal(["WindowStartRequired"], result.Errors);
    }

    [Theory]
    [InlineData(20, 8)]  // start after end
    [InlineData(8, 8)]   // start equal to end
    [InlineData(22, 1)]  // crosses midnight, refused on purpose
    public async Task Start_must_be_before_end(int startHour, int endHour)
    {
        var window = Window(TimeWindowType.FridayAndHolidayEve, At(startHour), At(endHour));

        var result = await _service.SaveAsync(Settings(windows: window));

        Assert.Equal(["WindowStartMustBeBeforeEnd"], result.Errors);
    }

    [Fact]
    public async Task Saturday_night_may_not_have_a_start_time()
    {
        var window = Window(TimeWindowType.SaturdayNight, At(21), At(23));

        var result = await _service.SaveAsync(Settings(windows: window));

        Assert.Equal(["SaturdayNightStartNotAllowed"], result.Errors);
    }

    [Fact]
    public async Task Saturday_night_with_only_an_end_or_nothing_is_accepted()
    {
        var withEnd = await _service.SaveAsync(
            Settings(windows: Window(TimeWindowType.SaturdayNight, null, At(23))));
        var unset = await _service.SaveAsync(
            Settings(windows: Window(TimeWindowType.SaturdayNight, null, null)));

        Assert.True(withEnd.Succeeded);
        Assert.True(unset.Succeeded);
    }

    [Fact]
    public async Task The_same_window_type_twice_is_refused()
    {
        var result = await _service.SaveAsync(Settings(windows:
        [
            Window(TimeWindowType.Main, At(8), At(20)),
            Window(TimeWindowType.Main, At(9), At(19))
        ]));

        Assert.Equal(["WindowDuplicated"], result.Errors);
    }

    [Fact]
    public async Task An_unknown_window_type_is_refused()
    {
        var result = await _service.SaveAsync(
            Settings(windows: Window((TimeWindowType)99, At(8), At(20))));

        Assert.Equal(["WindowTypeInvalid"], result.Errors);
    }

    [Fact]
    public async Task All_errors_come_together_and_each_code_once()
    {
        var result = await _service.SaveAsync(Settings(name: "", windows:
        [
            Window(TimeWindowType.Main, At(20), At(8)),
            Window(TimeWindowType.Evening, At(22), At(21))
        ]));

        Assert.Equal(["HouseholdNameRequired", "WindowStartMustBeBeforeEnd"], result.Errors);
    }

    [Fact]
    public async Task Nothing_is_saved_when_there_is_an_error()
    {
        await _service.SaveAsync(Settings(name: ""));

        Assert.Equal(0, _store.SaveCalls);
    }

    [Fact]
    public async Task When_there_is_no_household_the_store_refuses_and_the_error_is_reported()
    {
        _store.HasHousehold = false;

        var result = await _service.SaveAsync(Settings());

        Assert.Equal(["HouseholdNotFound"], result.Errors);
    }

    [Fact]
    public async Task Get_returns_what_the_store_holds_or_null_without_a_household()
    {
        _store.Saved = Settings("Levi family");
        var found = await _service.GetAsync();

        _store.HasHousehold = false;
        var missing = await _service.GetAsync();

        Assert.Equal("Levi family", found!.Name);
        Assert.Null(missing);
    }

    // Keeps the last saved settings in memory, and counts the saves.
    private sealed class FakeSettingsStore : ISettingsStore
    {
        public bool HasHousehold { get; set; } = true;
        public HouseholdSettings? Saved { get; set; }
        public int SaveCalls { get; private set; }

        public Task<HouseholdSettings?> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(HasHousehold ? Saved : null);

        public Task<bool> SaveAsync(HouseholdSettings settings, CancellationToken cancellationToken = default)
        {
            if (!HasHousehold)
            {
                return Task.FromResult(false);
            }

            SaveCalls++;
            Saved = settings;
            return Task.FromResult(true);
        }
    }
}
