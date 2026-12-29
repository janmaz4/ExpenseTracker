using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.Dtos;

/// <summary>Data for a new user.</summary>
public class CreateUserRequest : UpdateUserRequest
{
    /// <summary>Password hash. Stored exactly as given.</summary>
    [Required]
    public string PasswordHash {get; set;} = string.Empty;
}
