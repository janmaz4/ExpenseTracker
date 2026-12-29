using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.Api.Dtos;

/// <summary>Data for updating a user. The password cannot be changed here.</summary>
public class UpdateUserRequest
{
    /// <summary>Email address.</summary>
    [Required]
    public string Email {get; set;} = string.Empty;
    /// <summary>Username.</summary>
    [Required]
    public string Username {get; set;} = string.Empty;
}
