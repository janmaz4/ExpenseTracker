using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates, reads, updates and deletes transaction categories. Each category belongs to one user.</summary>
[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _context;

    /// <summary>Creates the controller with the given database context.</summary>
    public CategoriesController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>Adds a category.</summary>
    /// <param name="request">Data for a new category.</param>
    /// <response code="200">The saved category.</response>
    /// <response code="400">A required field is missing, or the user does not exist.</response>
    [HttpPost]
    public async Task<IActionResult> AddCategory([FromBody] CreateCategoryRequest request)
    {
        if (!await _context.Users.AnyAsync(u => u.Id == request.UserId))
        {
            ModelState.AddModelError(nameof(request.UserId), "The user does not exist.");
            return ValidationProblem(ModelState);
        }

        var category = new Category { UserId = request.UserId!.Value, Name = request.Name };
        _context.Category.Add(category);
        await _context.SaveChangesAsync();
        return Ok(CategoryResponse.From(category));
    }

    /// <summary>Returns a single category.</summary>
    /// <param name="id">Category ID.</param>
    /// <response code="200">The requested category.</response>
    /// <response code="404">The category does not exist.</response>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetCategory(int id)
    {
        var category = await _context.Category.FindAsync(id);
        if(category == null)
        {
            return NotFound();
        }
        return Ok(CategoryResponse.From(category));
    }
    /// <summary>Returns the categories of all users.</summary>
    /// <response code="200">List of categories.</response>
    [HttpGet]
    public async Task<IActionResult> GetCategories()
    {
        var categories = await _context.Category.AsNoTracking().ToListAsync();
        return Ok(categories.Select(CategoryResponse.From));
    }

    /// <summary>Returns the categories of a user.</summary>
    /// <remarks>The list is empty when the user has no categories or does not exist.</remarks>
    /// <param name="userId">User ID.</param>
    /// <response code="200">List of the user's categories.</response>
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetCategoriesByUser(int userId)
    {
        var categories = await _context.Category.AsNoTracking().Where(c => c.UserId == userId).ToListAsync();
        return Ok(categories.Select(CategoryResponse.From));
    }

    /// <summary>Renames a category.</summary>
    /// <param name="id">Category ID.</param>
    /// <param name="request">New category data.</param>
    /// <response code="200">The updated category.</response>
    /// <response code="400">The name is missing or empty.</response>
    /// <response code="404">The category does not exist.</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCategory(int id, [FromBody] UpdateCategoryRequest request)
    {
        var category = await _context.Category.FindAsync(id);
        if(category == null)
        {
            return NotFound();
        }
        category.Name = request.Name;
        await _context.SaveChangesAsync();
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
        var category = await _context.Category.FindAsync(id);
        if(category == null)
        {
            return NotFound();
        }
        if (await _context.Transactions.AnyAsync(t => t.CategoryId == id))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict,
                detail: "The category is used by transactions and cannot be deleted.");
        }
        _context.Category.Remove(category);
        await _context.SaveChangesAsync();
        return NoContent();
    }
}
