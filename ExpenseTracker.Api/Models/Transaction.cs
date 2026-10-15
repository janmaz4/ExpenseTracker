namespace ExpenseTracker.Api.Models;

public class Transaction
{
    public int Id {get; set; }
    public Category? Category {get; set; } = null;
    public User? User {get; set;} = null;
    public decimal Amount {get;set;}
    public DateTime Date {get; set;}
    public string Description {get; set;} = string.Empty;
}