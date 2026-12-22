using HouseholdTasks.Core.Settings;
using HouseholdTasks.Data.Settings;
using HouseholdTasks.Service.Settings;

namespace HouseholdTasks.Web.Settings;

public static class SettingsServiceCollectionExtensions
{
    // Connects the settings pieces: the use case (Service) and the part it needs (implemented in Data).
    // Scoped means one instance per request, like the DbContext that the store uses.
    public static IServiceCollection AddSettings(this IServiceCollection services)
    {
        services.AddScoped<ISettingsStore, SettingsStore>();
        services.AddScoped<SettingsService>();
        return services;
    }
}
