using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly AppDbContext _context;

    public CategoriesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost]
    public async Task<IActionResult> AddCategory([FromBody] Category category)
    {
        _context.Category.Add(category);
        await _context.SaveChangesAsync();
        return Ok(category);
    }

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
    [HttpGet]
    public async Task<IActionResult> GetCategories(int id)
    {
        var categories = await _context.Category.ToListAsync();
        return Ok(categories);
    }
}