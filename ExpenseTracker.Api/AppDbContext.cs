using Microsoft.EntityFrameworkCore;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api;

/// <summary>The application's database context.</summary>
public class AppDbContext : DbContext
{
    /// <summary>Creates the context with the given options.</summary>
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {

    }
    /// <summary>Users.</summary>
    public DbSet<User> Users {get;set;} = null!;
    /// <summary>Transaction categories.</summary>
    public DbSet<Category> Category {get;set;} = null!;
    /// <summary>Transactions.</summary>
    public DbSet<Transaction> Transactions {get;set;} = null!;
}