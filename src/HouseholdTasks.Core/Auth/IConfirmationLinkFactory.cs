namespace HouseholdTasks.Core.Auth;

/// <summary>Builds the full link that is put in the confirmation email.</summary>
public interface IConfirmationLinkFactory
{
    /// <returns>A full URL with a one-time token. It stops working after a day.</returns>
    Task<string> CreateAsync(string userId);
}
