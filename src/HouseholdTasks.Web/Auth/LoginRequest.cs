using System.ComponentModel.DataAnnotations;

namespace HouseholdTasks.Web.Auth;

public sealed class LoginRequest
{
    [Required(ErrorMessage = "EmailInvalid")]
    [StringLength(320, ErrorMessage = "EmailInvalid")]
    [EmailAddress(ErrorMessage = "EmailInvalid")]
    public string? Email { get; init; }

    [Required(ErrorMessage = "PasswordInvalid")]
    [StringLength(128, ErrorMessage = "PasswordInvalid")]
    public string? Password { get; init; }
}
