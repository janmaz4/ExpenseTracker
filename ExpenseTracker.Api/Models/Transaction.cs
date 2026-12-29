namespace ExpenseTracker.Api.Models;

/// <summary>A user's transaction.</summary>
public class Transaction
{
    /// <summary>Transaction ID.</summary>
    public int Id {get; set; }
    /// <summary>Category foreign key.</summary>
    public int? CategoryId {get; set; }
    /// <summary>The category. <c>null</c> when it was not loaded from the database.</summary>
    public Category? Category {get; set; } = null;
    /// <summary>Owner foreign key.</summary>
    public int? UserId {get; set; }
    /// <summary>The owner. <c>null</c> when it was not loaded from the database.</summary>
    public User? User {get; set;} = null;
    /// <summary>Transaction amount.</summary>
    public decimal Amount {get;set;}
    /// <summary>Transaction date. Must be in UTC because the column type is <c>timestamptz</c>.</summary>
    public DateTime Date {get; set;}
    /// <summary>Transaction description.</summary>
    public string Description {get; set;} = string.Empty;
}