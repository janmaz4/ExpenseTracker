namespace ExpenseTracker.Api.Models;

/// <summary>An application user.</summary>
public class User
{
    /// <summary>User ID.</summary>
    public int Id {get; set; }
    /// <summary>Email address.</summary>
    public string Email {get; set; } = string.Empty;
    /// <summary>Password hash. Must never appear in API responses.</summary>
    public string PasswordHash{get; set;} = string.Empty;
    /// <summary>Username.</summary>
    public string Username {get; set;} = string.Empty;
    /// <summary>Account creation date in UTC.</summary>
    public DateTime CreatedAt {get; set; } = DateTime.UtcNow;

    /// <summary>The user's transactions.</summary>
    public ICollection<Transaction> Transactions {get; set; } = new List<Transaction>();
}