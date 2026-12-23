using System.ComponentModel.DataAnnotations;

namespace HouseholdTasks.Web.Auth;

public sealed class DeleteAccountRequest
{
    // The person types her own email to confirm. The service checks that it matches the account.
    [Required(ErrorMessage = "EmailInvalid")]
    [StringLength(320, ErrorMessage = "EmailInvalid")]
    public string? ConfirmEmail { get; init; }

    // Needed only when the account has a password (not for an account that signs in with Google only).
    // The service decides, so it is optional here.
    [StringLength(128, ErrorMessage = "PasswordInvalid")]
    public string? Password { get; init; }
}
