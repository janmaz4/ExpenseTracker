namespace ExpenseTracker.Api.Models;

/// <summary>An application user.</summary>
public class User
{
    /// <summary>User ID.</summary>
    public int Id {get; set; }
    /// <summary>Email address, unique and normalized with <see cref="NormalizeEmail"/>.</summary>
    public string Email {get; set; } = string.Empty;
    /// <summary>Password hash, empty when the user only logs in with Google. Must never appear in API responses.</summary>
    public string PasswordHash{get; set;} = string.Empty;
    /// <summary>Username.</summary>
    public string Username {get; set;} = string.Empty;
    /// <summary>Account creation date in UTC.</summary>
    public DateTime CreatedAt {get; set; } = DateTime.UtcNow;
    /// <summary>ID of the connected Google account.</summary>
    public string? GoogleId {get; set;}
    /// <summary>Whether the user proved that the email is theirs, with Google or a password reset code.</summary>
    public bool EmailConfirmed {get; set;}
    /// <summary>Failed password logins since the last successful one or the last block.</summary>
    public int FailedLogins {get; set;}
    /// <summary>Logging in with a password is blocked until this time, in UTC.</summary>
    public DateTime? LockedUntil {get; set;}
    /// <summary>Hash of the password reset code.</summary>
    public string? ResetCodeHash {get; set;}
    /// <summary>When the password reset code stops working, in UTC.</summary>
    public DateTime? ResetCodeExpiresAt {get; set;}
    /// <summary>Increased to invalidate all login tokens issued so far.</summary>
    public int TokenVersion {get; set;}

    /// <summary>Returns the form in which emails are stored and compared.</summary>
    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}