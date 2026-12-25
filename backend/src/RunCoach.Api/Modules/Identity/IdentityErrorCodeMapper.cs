using Microsoft.AspNetCore.Identity;

namespace RunCoach.Api.Modules.Identity;

/// <summary>
/// Maps Identity error codes to form fields using the codes in IdentityErrorDescriber.
/// </summary>
public static class IdentityErrorCodeMapper
{
    public static string Map(IdentityError error)
    {
        ArgumentNullException.ThrowIfNull(error);
        return error.Code switch
        {
            nameof(IdentityErrorDescriber.PasswordTooShort) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordRequiresUniqueChars) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordRequiresNonAlphanumeric) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordRequiresDigit) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordRequiresLower) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordRequiresUpper) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.PasswordMismatch) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.UserAlreadyHasPassword) => IdentityErrorBuckets.Password,
            nameof(IdentityErrorDescriber.InvalidEmail) => IdentityErrorBuckets.Email,
            nameof(IdentityErrorDescriber.DuplicateEmail) => IdentityErrorBuckets.Email,
            nameof(IdentityErrorDescriber.InvalidUserName) => IdentityErrorBuckets.UserName,
            nameof(IdentityErrorDescriber.DuplicateUserName) => IdentityErrorBuckets.UserName,
            nameof(IdentityErrorDescriber.InvalidRoleName) => IdentityErrorBuckets.Role,
            nameof(IdentityErrorDescriber.DuplicateRoleName) => IdentityErrorBuckets.Role,
            nameof(IdentityErrorDescriber.UserAlreadyInRole) => IdentityErrorBuckets.Role,
            nameof(IdentityErrorDescriber.UserNotInRole) => IdentityErrorBuckets.Role,
            nameof(IdentityErrorDescriber.ConcurrencyFailure) => IdentityErrorBuckets.General,
            nameof(IdentityErrorDescriber.InvalidToken) => IdentityErrorBuckets.General,
            nameof(IdentityErrorDescriber.RecoveryCodeRedemptionFailed) => IdentityErrorBuckets.General,
            nameof(IdentityErrorDescriber.LoginAlreadyAssociated) => IdentityErrorBuckets.General,
            nameof(IdentityErrorDescriber.UserLockoutNotEnabled) => IdentityErrorBuckets.General,
            nameof(IdentityErrorDescriber.DefaultError) => IdentityErrorBuckets.General,
            _ => IdentityErrorBuckets.General,
        };
    }
}
