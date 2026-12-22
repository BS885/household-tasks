using System.ComponentModel.DataAnnotations;

namespace HouseholdTasks.Web.Auth;

public sealed class ForgotPasswordRequest
{
    [Required(ErrorMessage = "EmailInvalid")]
    [StringLength(320, ErrorMessage = "EmailInvalid")]
    [EmailAddress(ErrorMessage = "EmailInvalid")]
    public string? Email { get; init; }
}

public sealed class ResetPasswordRequest
{
    [Required(ErrorMessage = "InvalidToken")]
    [StringLength(450, ErrorMessage = "InvalidToken")]
    public string? UserId { get; init; }

    [Required(ErrorMessage = "InvalidToken")]
    [StringLength(2048, ErrorMessage = "InvalidToken")]
    public string? Token { get; init; }

    [Required(ErrorMessage = "PasswordInvalid")]
    [StringLength(128, ErrorMessage = "PasswordInvalid")]
    public string? NewPassword { get; init; }
}
