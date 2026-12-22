namespace ExpenseTracker.Api.Models;

/// <summary>A transaction category.</summary>
public class Category
{
    /// <summary>Category ID.</summary>
    public int Id {get; set; }
    /// <summary>Category name.</summary>
    public string Name {get; set; } = string.Empty;
}