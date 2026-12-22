using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates and reads transaction categories.</summary>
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
    /// <param name="category">Data for a new category.</param>
    /// <response code="200">The saved category.</response>
    /// <response code="400">The data is invalid.</response>
    [HttpPost]
    public async Task<IActionResult> AddCategory([FromBody] Category category)
    {
        _context.Category.Add(category);
        await _context.SaveChangesAsync();
        return Ok(category);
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
        return Ok(category);
    }
    /// <summary>Returns all categories.</summary>
    /// <param name="id">Not used.</param>
    /// <response code="200">List of categories.</response>
    [HttpGet]
    public async Task<IActionResult> GetCategories(int id)
    {
        var categories = await _context.Category.ToListAsync();
        return Ok(categories);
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
        return Ok(category);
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
