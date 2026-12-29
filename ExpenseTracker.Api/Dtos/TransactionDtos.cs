using System.ComponentModel.DataAnnotations;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Dtos;

// Fields are nullable so that [Required] rejects missing values instead of defaulting to 0 or 0001-01-01.
/// <summary>Data shared by new and updated transactions.</summary>
public abstract class TransactionRequest
{
    /// <summary>Transaction amount.</summary>
    [Required]
    public decimal? Amount {get; set;}
    /// <summary>Transaction date. Treated as UTC when it has no time zone.</summary>
    [Required]
    public DateTime? Date {get; set;}
    /// <summary>Transaction description, empty by default.</summary>
    public string Description {get; set;} = string.Empty;
}

// Does not accept UserId because a transaction never changes its owner.
/// <summary>Data for updating a transaction.</summary>
public class UpdateTransactionRequest : TransactionRequest
{
    /// <summary>ID of a category that belongs to the owner of the transaction.</summary>
    [Required]
    public int? CategoryId {get; set;}
}

/// <summary>Data for a new transaction. AI chooses its category from the description.</summary>
public class CreateTransactionRequest : TransactionRequest
{
    /// <summary>ID of an existing user who owns the transaction.</summary>
    [Required]
    public int? UserId {get; set;}
}

/// <summary>Data for a new transaction whose category was chosen by the user.</summary>
public class CreateManualTransactionRequest : CreateTransactionRequest
{
    /// <summary>ID of a category that belongs to the user.</summary>
    [Required]
    public int? CategoryId {get; set;}
}

/// <summary>A transaction returned by the API.</summary>
/// <param name="Id">Transaction ID.</param>
/// <param name="UserId">Owner's user ID.</param>
/// <param name="CategoryId">Category ID.</param>
/// <param name="Amount">Transaction amount.</param>
/// <param name="Date">Transaction date in UTC.</param>
/// <param name="Description">Transaction description.</param>
public record TransactionResponse(int Id, int? UserId, int? CategoryId, decimal Amount, DateTime Date, string Description)
{
    /// <summary>Creates a response from the entity.</summary>
    public static TransactionResponse From(Transaction t) =>
        new(t.Id, t.UserId, t.CategoryId, t.Amount, t.Date, t.Description);
}
