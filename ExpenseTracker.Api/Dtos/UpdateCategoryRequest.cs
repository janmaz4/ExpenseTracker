using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.Dtos;

/// <summary>Data for updating a category.</summary>
public class UpdateCategoryRequest
{
    /// <summary>Category name.</summary>
    [Required]
    public string Name {get; set;} = string.Empty;
}
