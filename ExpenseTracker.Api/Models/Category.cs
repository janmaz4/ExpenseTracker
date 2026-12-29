namespace ExpenseTracker.Api.Models;

/// <summary>A transaction category owned by one user.</summary>
public class Category
{
    /// <summary>Category ID.</summary>
    public int Id {get; set; }
    /// <summary>Owner foreign key.</summary>
    public int UserId {get; set; }
    /// <summary>The owner. <c>null</c> when it was not loaded from the database.</summary>
    public User? User {get; set; } = null;
    /// <summary>Category name.</summary>
    public string Name {get; set; } = string.Empty;
    /// <summary>Color on charts, as <c>#rrggbb</c>.</summary>
    public string Color {get; set; } = string.Empty;
}
