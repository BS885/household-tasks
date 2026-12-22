using System.ComponentModel.DataAnnotations;

namespace HouseholdTasks.Web.Auth;

public sealed class ResendConfirmationRequest
{
    [Required(ErrorMessage = "EmailInvalid")]
    [StringLength(320, ErrorMessage = "EmailInvalid")]
    [EmailAddress(ErrorMessage = "EmailInvalid")]
    public string? Email { get; init; }
}
