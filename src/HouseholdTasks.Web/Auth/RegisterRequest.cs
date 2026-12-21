using System.ComponentModel.DataAnnotations;

namespace HouseholdTasks.Web.Auth;

/// <summary>
/// The sign-up request. The attributes check only the shape of the input.
/// The error messages are codes (not texts), so the React app can show them in Hebrew.
/// Limits match the database columns (email 320, household name 100).
/// The password limit protects the server: hashing a huge password is expensive.
/// </summary>
public sealed class RegisterRequest
{
    [Required(ErrorMessage = "EmailInvalid")]
    [StringLength(320, ErrorMessage = "EmailInvalid")]
    [EmailAddress(ErrorMessage = "EmailInvalid")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "PasswordInvalid")]
    [StringLength(128, ErrorMessage = "PasswordInvalid")]
    public string? Password { get; init; }

    [Required(ErrorMessage = "HouseholdNameInvalid")]
    [StringLength(100, ErrorMessage = "HouseholdNameInvalid")]
    public string? HouseholdName { get; init; }
}
