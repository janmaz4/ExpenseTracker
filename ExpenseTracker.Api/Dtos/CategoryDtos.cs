using System.ComponentModel.DataAnnotations;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

// Does not accept UserId: the owner is always the logged-in user.
/// <summary>Data for a new or renamed category.</summary>
public class CategoryRequest
{
    /// <summary>Category name.</summary>
    [Required]
    public string Name {get; set;} = string.Empty;
}

/// <summary>A category returned by the API.</summary>
/// <param name="Id">Category ID.</param>
/// <param name="UserId">Owner's user ID.</param>
/// <param name="Name">Category name.</param>
public record CategoryResponse(int Id, int UserId, string Name)
{
    /// <summary>Creates a response from the entity.</summary>
    public static CategoryResponse From(Category c) => new(c.Id, c.UserId, c.Name);
}
