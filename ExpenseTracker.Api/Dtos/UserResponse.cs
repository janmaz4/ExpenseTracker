using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

/// <summary>A user returned by the API, without the password hash.</summary>
/// <param name="Id">User ID.</param>
/// <param name="Email">Email address.</param>
/// <param name="Username">Username.</param>
/// <param name="CreatedAt">Account creation date in UTC.</param>
public record UserResponse(int Id, string Email, string Username, DateTime CreatedAt)
{
    /// <summary>Creates a response from the entity.</summary>
    public static UserResponse From(User u) => new(u.Id, u.Email, u.Username, u.CreatedAt);
}
