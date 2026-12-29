using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Auth;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Reads, updates and deletes the logged-in user's account. Responses never include the password hash.</summary>
[ApiController]
[Route("api/[controller]/me")]
public class UsersController(AppDbContext context) : ControllerBase
{
    /// <summary>Returns the logged-in user.</summary>
    /// <response code="200">The user.</response>
    [HttpGet]
    public async Task<IActionResult> GetMe()
    {
        var userId = User.GetUserId();
        return Ok(UserResponse.From(await context.Users.AsNoTracking().FirstAsync(u => u.Id == userId)));
    }

    /// <summary>Updates the email and username of the logged-in user.</summary>
    /// <param name="request">New user data.</param>
    /// <response code="200">The updated user.</response>
    /// <response code="400">A required field is missing or invalid.</response>
    /// <response code="409">The email is already taken.</response>
    [HttpPut]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateUserRequest request)
    {
        var userId = User.GetUserId();
        var user = await context.Users.FirstAsync(u => u.Id == userId);
        var email = Models.User.NormalizeEmail(request.Email);
        if (email != user.Email)
        {
            user.Email = email;
            user.EmailConfirmed = false;
            // A code sent to the old address must not work anymore.
            user.ResetCodeHash = null;
            user.ResetCodeExpiresAt = null;
        }
        user.Username = request.Username;
        if (!await context.TrySaveUserAsync(user))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, detail: "The email is already taken.");
        }
        return Ok(UserResponse.From(user));
    }

    /// <summary>Permanently deletes the logged-in user together with all their transactions and categories.</summary>
    /// <response code="204">The user was deleted.</response>
    [HttpDelete]
    public async Task<IActionResult> DeleteMe()
    {
        var userId = User.GetUserId();
        // Either everything is deleted or nothing is.
        await using var dbTransaction = await context.Database.BeginTransactionAsync();
        await context.Transactions.Where(t => t.UserId == userId).ExecuteDeleteAsync();
        await context.Category.Where(c => c.UserId == userId).ExecuteDeleteAsync();
        await context.Users.Where(u => u.Id == userId).ExecuteDeleteAsync();
        await dbTransaction.CommitAsync();
        return NoContent();
    }
}
