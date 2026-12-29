using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Auth;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates, reads, updates and deletes the transaction categories of the logged-in user.</summary>
[ApiController]
[Route("api/[controller]")]
public class CategoriesController(AppDbContext context) : ControllerBase
{
    /// <summary>Adds a category.</summary>
    /// <param name="request">Data for a new category.</param>
    /// <response code="200">The saved category.</response>
    /// <response code="400">The name is missing or empty, or the color is invalid.</response>
    [HttpPost]
    public async Task<IActionResult> AddCategory([FromBody] CategoryRequest request)
    {
        var userId = User.GetUserId();
        var color = request.Color ?? CategoryColors.PickUnused(
            await context.Category.Where(c => c.UserId == userId).Select(c => c.Color).ToListAsync());
        var category = new Category { UserId = userId, Name = request.Name, Color = color.ToLowerInvariant() };
        context.Category.Add(category);
        await context.SaveChangesAsync();
        return Ok(CategoryResponse.From(category));
    }

    /// <summary>Returns a single category.</summary>
    /// <param name="id">Category ID.</param>
    /// <response code="200">The requested category.</response>
    /// <response code="404">The category does not exist.</response>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetCategory(int id)
    {
        var category = await FindOwnAsync(id);
        if (category == null)
        {
            return NotFound();
        }
        return Ok(CategoryResponse.From(category));
    }

    /// <summary>Returns all categories of the logged-in user.</summary>
    /// <response code="200">List of categories.</response>
    [HttpGet]
    public async Task<IActionResult> GetCategories()
    {
        var userId = User.GetUserId();
        var categories = await context.Category.AsNoTracking().Where(c => c.UserId == userId).OrderBy(c => c.Id).ToListAsync();
        return Ok(categories.Select(CategoryResponse.From));
    }

    /// <summary>Changes the name and color of a category.</summary>
    /// <param name="id">Category ID.</param>
    /// <param name="request">New category data.</param>
    /// <response code="200">The updated category.</response>
    /// <response code="400">The name is missing or empty, or the color is invalid.</response>
    /// <response code="404">The category does not exist.</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] CategoryRequest request)
    {
        var category = await FindOwnAsync(id);
        if (category == null)
        {
            return NotFound();
        }
        category.Name = request.Name;
        category.Color = request.Color?.ToLowerInvariant() ?? category.Color;
        await context.SaveChangesAsync();
        return Ok(CategoryResponse.From(category));
    }

    /// <summary>Permanently deletes a category that has no transactions.</summary>
    /// <param name="id">Category ID.</param>
    /// <response code="204">The category was deleted.</response>
    /// <response code="404">The category does not exist.</response>
    /// <response code="409">The category is used by at least one transaction.</response>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await FindOwnAsync(id);
        if (category == null)
        {
            return NotFound();
        }
        if (await context.Transactions.AnyAsync(t => t.CategoryId == id))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                detail: "The category is used by transactions and cannot be deleted.");
        }
        context.Category.Remove(category);
        await context.SaveChangesAsync();
        return NoContent();
    }

    // Returns null also for a category of another user, so that its existence is not revealed.
    private Task<Category?> FindOwnAsync(int id)
    {
        var userId = User.GetUserId();
        return context.Category.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
    }
}
