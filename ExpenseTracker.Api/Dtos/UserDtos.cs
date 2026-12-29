using System.ComponentModel.DataAnnotations;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

/// <summary>Data for updating a user. The password cannot be changed here.</summary>
public class UpdateUserRequest
{
    /// <summary>Email address.</summary>
    [Required, EmailAddress]
    public string Email {get; set;} = string.Empty;
    /// <summary>Username.</summary>
    [Required]
    public string Username {get; set;} = string.Empty;
}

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
