using System.ComponentModel.DataAnnotations;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

// Updates do not accept UserId because a category never changes its owner.
/// <summary>Data for updating a category.</summary>
public class UpdateCategoryRequest
{
    /// <summary>Category name.</summary>
    [Required]
    public string Name {get; set;} = string.Empty;
}

/// <summary>Data for a new category.</summary>
public class CreateCategoryRequest : UpdateCategoryRequest
{
    /// <summary>ID of an existing user who owns the category.</summary>
    [Required]
    public int? UserId {get; set;}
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
