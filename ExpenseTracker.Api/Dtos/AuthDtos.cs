using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.Dtos;

/// <summary>Data for a new account.</summary>
public class RegisterRequest : UpdateUserRequest
{
    /// <summary>Password, 8 to 128 characters. Only its hash is stored.</summary>
    [Required, StringLength(128, MinimumLength = 8)]
    public string Password {get; set;} = string.Empty;
}

/// <summary>Login data.</summary>
public class LoginRequest
{
    /// <summary>Email address. Letter case does not matter.</summary>
    [Required]
    public string Email {get; set;} = string.Empty;
    /// <summary>Password.</summary>
    [Required, StringLength(128)]
    public string Password {get; set;} = string.Empty;
}

/// <summary>Result of a successful login.</summary>
/// <param name="Token">Token to send in the header <c>Authorization: Bearer TOKEN</c>.</param>
/// <param name="ExpiresAt">When the token stops working, in UTC.</param>
public record LoginResponse(string Token, DateTime ExpiresAt);

/// <summary>Data for logging in with Google.</summary>
public class GoogleLoginRequest
{
    /// <summary>ID token (<c>credential</c>) received from the Google sign-in button.</summary>
    [Required]
    public string IdToken {get; set;} = string.Empty;
}

/// <summary>Data for requesting a password reset.</summary>
public class ForgotPasswordRequest
{
    /// <summary>Email address of the account.</summary>
    [Required]
    public string Email {get; set;} = string.Empty;
}

/// <summary>Data for setting a new password.</summary>
public class ResetPasswordRequest
{
    /// <summary>The code from the email.</summary>
    [Required]
    public string Code {get; set;} = string.Empty;
    /// <summary>New password, 8 to 128 characters.</summary>
    [Required, StringLength(128, MinimumLength = 8)]
    public string NewPassword {get; set;} = string.Empty;
}
