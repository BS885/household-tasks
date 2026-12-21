namespace HouseholdTasks.Core.Auth;

/// <summary>Answers one question: is this email on the approved list?</summary>
public interface IAllowedEmailList
{
    /// <param name="normalizedEmail">Already passed through <see cref="EmailNormalizer"/>.</param>
    Task<bool> ContainsAsync(string normalizedEmail, CancellationToken cancellationToken = default);
}
