using System.ComponentModel.DataAnnotations;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

// Does not accept UserId: the owner is always the logged-in user.
/// <summary>Data for a new or changed category.</summary>
public class CategoryRequest
{
    /// <summary>Category name.</summary>
    [Required]
    public string Name {get; set;} = string.Empty;
    /// <summary>Color as <c>#rrggbb</c>. When omitted, a new category gets an unused color and an existing one keeps its own.</summary>
    [RegularExpression("^#[0-9a-fA-F]{6}$")]
    public string? Color {get; set;}
}

/// <summary>A category returned by the API.</summary>
/// <param name="Id">Category ID.</param>
/// <param name="UserId">Owner's user ID.</param>
/// <param name="Name">Category name.</param>
/// <param name="Color">Color as <c>#rrggbb</c>.</param>
public record CategoryResponse(int Id, int UserId, string Name, string Color)
{
    /// <summary>Creates a response from the entity.</summary>
    public static CategoryResponse From(Category c) => new(c.Id, c.UserId, c.Name, c.Color);
}
