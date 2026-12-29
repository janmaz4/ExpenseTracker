using Microsoft.EntityFrameworkCore;
using ExpenseTracker.Api.Models;
using Npgsql;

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

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
        modelBuilder.Entity<User>().HasIndex(u => u.GoogleId).IsUnique();
    }

    /// <summary>Saves a new or changed user.</summary>
    /// <returns><c>false</c> when the email belongs to another user. Nothing is saved then.</returns>
    public async Task<bool> TrySaveUserAsync(User user)
    {
        if (await Users.AnyAsync(u => u.Email == user.Email && u.Id != user.Id))
        {
            return false;
        }
        try
        {
            await SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Someone else took the email between the check and the save.
            return false;
        }
    }
}