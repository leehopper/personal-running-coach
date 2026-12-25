using System.ComponentModel.DataAnnotations;

namespace RunCoach.Api.Modules.Identity.Contracts;

/// <summary>
/// Validate the email address and minimum password length before creating
/// an account. Identity checks password complexity and uniqueness.
/// </summary>
public sealed record RegisterRequestDto(
    [Required, EmailAddress, MaxLength(254)]
    string Email,
    [Required, MinLength(12), MaxLength(128)]
    string Password);
