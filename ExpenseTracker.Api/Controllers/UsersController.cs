using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates and reads users. Responses never include the password hash.</summary>
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _context;

    /// <summary>Creates the controller with the given database context.</summary>
    public UsersController(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>Adds a user.</summary>
    /// <param name="request">Data for a new user.</param>
    /// <response code="200">The saved user.</response>
    /// <response code="400">The data is invalid.</response>
    [HttpPost]
    public async Task<IActionResult> AddUser([FromBody] CreateUserRequest request)
    {
        var user = new User
        {
            Email = request.Email,
            Username = request.Username,
            PasswordHash = request.PasswordHash
        };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return Ok(UserResponse.From(user));
    }

    /// <summary>Returns a single user.</summary>
    /// <param name="id">User ID.</param>
    /// <response code="200">The requested user.</response>
    /// <response code="404">The user does not exist.</response>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetUser(int id)
    {
        var user = await _context.Users.FindAsync(id);
        if(user == null)
        {
            return NotFound();
        }
        return Ok(UserResponse.From(user));
    }
    /// <summary>Returns all users.</summary>
    /// <param name="id">Not used.</param>
    /// <response code="200">List of users.</response>
    [HttpGet]
    public async Task<IActionResult> GetUsers(int id)
    {
        var users = await _context.Users.ToListAsync();
        return Ok(users.Select(UserResponse.From));
    }

    /// <summary>Updates the email and username of a user.</summary>
    /// <param name="id">User ID.</param>
    /// <param name="request">New user data.</param>
    /// <response code="200">The updated user.</response>
    /// <response code="400">A required field is missing or empty.</response>
    /// <response code="404">The user does not exist.</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserRequest request)
    {
        var user = await _context.Users.FindAsync(id);
        if(user == null)
        {
            return NotFound();
        }
        user.Email = request.Email;
        user.Username = request.Username;
        await _context.SaveChangesAsync();
        return Ok(UserResponse.From(user));
    }

    /// <summary>Permanently deletes a user together with all their transactions and categories.</summary>
    /// <param name="id">User ID.</param>
    /// <response code="204">The user was deleted.</response>
    /// <response code="404">The user does not exist.</response>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUser(int id)
    {
        // Either everything is deleted or nothing is.
        await using var dbTransaction = await _context.Database.BeginTransactionAsync();
        await _context.Transactions.Where(t => t.UserId == id).ExecuteDeleteAsync();
        await _context.Category.Where(c => c.UserId == id).ExecuteDeleteAsync();
        var deleted = await _context.Users.Where(u => u.Id == id).ExecuteDeleteAsync();
        await dbTransaction.CommitAsync();
        return deleted == 0 ? NotFound() : NoContent();
    }
}
