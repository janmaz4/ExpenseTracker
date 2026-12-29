using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates, reads, updates and deletes transactions.</summary>
[ApiController]
[Route("api/[controller]")]
public class TransactionController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly TransactionClassifier _classifier;
    private readonly ILogger<TransactionController> _logger;

    /// <summary>Creates the controller with its dependencies.</summary>
    public TransactionController(AppDbContext context, TransactionClassifier classifier, ILogger<TransactionController> logger)
    {
        _context = context;
        _classifier = classifier;
        _logger = logger;
    }

    /// <summary>Adds a transaction. AI chooses one of the user's categories from the description.</summary>
    /// <remarks>
    /// The date is stored in UTC. A date without a time zone is treated as UTC.
    /// On 422 and 503 nothing is saved and the response lists the user's <c>categories</c>:
    /// ask the user to choose one and send the transaction to <c>POST /api/transaction/manual</c>.
    /// </remarks>
    /// <param name="request">Data for a new transaction.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The saved transaction.</response>
    /// <response code="400">A required field is missing, the user does not exist, or the user has too few categories.</response>
    /// <response code="422">AI could not settle on a category. The user has to choose one.</response>
    /// <response code="503">The AI service is unavailable. The user has to choose a category.</response>
    [HttpPost]
    public async Task<IActionResult> AddTransaction([FromBody] CreateTransactionRequest request, CancellationToken cancellationToken)
    {
        if (!await _context.Users.AnyAsync(u => u.Id == request.UserId, cancellationToken))
        {
            ModelState.AddModelError(nameof(request.UserId), "The user does not exist.");
            return ValidationProblem(ModelState);
        }

        var userCategories = await _context.Category.AsNoTracking()
            .Where(c => c.UserId == request.UserId).OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var categories = userCategories.DistinctBy(c => c.Name).ToList();
        if (string.IsNullOrWhiteSpace(request.Description))
        {
            ModelState.AddModelError(nameof(request.Description), "A description is required to choose a category.");
        }
        if (categories.Count < TransactionClassifier.MinCategories)
        {
            ModelState.AddModelError("Categories",
                $"Add a category first: at least {TransactionClassifier.MinCategories} different categories are required.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        Category? category;
        try
        {
            category = await _classifier.ClassifyAsync(request.Description, categories, cancellationToken);
        }
        catch (AiUnavailableException e)
        {
            _logger.LogError(e, "Could not classify a transaction.");
            return ManualChoiceRequired(StatusCodes.Status503ServiceUnavailable,
                "Automatic categorization is unavailable. Choose a category manually.", categories);
        }
        if (category == null)
        {
            return ManualChoiceRequired(StatusCodes.Status422UnprocessableEntity,
                "Could not choose a category automatically. Choose a category manually.", categories);
        }
        return await SaveNewAsync(request, category.Id);
    }

    /// <summary>Adds a transaction with a category chosen by the user, without using AI.</summary>
    /// <remarks>Meant for when automatic categorization returned 422 or 503. Dates work as in <c>POST /api/transaction</c>.</remarks>
    /// <param name="request">Data for a new transaction.</param>
    /// <response code="200">The saved transaction.</response>
    /// <response code="400">A required field is missing, the user does not exist, or the category does not belong to the user.</response>
    [HttpPost("manual")]
    public async Task<IActionResult> AddTransactionManually([FromBody] CreateManualTransactionRequest request)
    {
        if (!await _context.Users.AnyAsync(u => u.Id == request.UserId))
        {
            ModelState.AddModelError(nameof(request.UserId), "The user does not exist.");
        }
        else if (!await _context.Category.AnyAsync(c => c.Id == request.CategoryId && c.UserId == request.UserId))
        {
            ModelState.AddModelError(nameof(request.CategoryId), "The category does not exist or belongs to another user.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        return await SaveNewAsync(request, request.CategoryId!.Value);
    }

    /// <summary>Replaces the data of a transaction.</summary>
    /// <remarks>Requires the whole transaction: an omitted description is cleared. The owner cannot be changed.</remarks>
    /// <param name="id">Transaction ID.</param>
    /// <param name="request">New transaction data.</param>
    /// <response code="200">The updated transaction.</response>
    /// <response code="400">A required field is missing, or the category does not belong to the owner of the transaction.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTransaction(int id, [FromBody] UpdateTransactionRequest request)
    {
        var transaction = await _context.Transactions.FindAsync(id);
        if(transaction == null)
        {
            return NotFound();
        }
        if (!await _context.Category.AnyAsync(c => c.Id == request.CategoryId && c.UserId == transaction.UserId))
        {
            ModelState.AddModelError(nameof(request.CategoryId), "The category does not exist or belongs to another user.");
            return ValidationProblem(ModelState);
        }

        transaction.CategoryId = request.CategoryId;
        transaction.Amount = request.Amount!.Value;
        transaction.Date = ToUtc(request.Date!.Value);
        transaction.Description = request.Description;
        await _context.SaveChangesAsync();
        return Ok(TransactionResponse.From(transaction));
    }

    /// <summary>Permanently deletes a transaction.</summary>
    /// <param name="id">Transaction ID.</param>
    /// <response code="204">The transaction was deleted.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTransaction(int id)
    {
        var transaction = await _context.Transactions.FindAsync(id);
        if(transaction == null)
        {
            return NotFound();
        }
        _context.Transactions.Remove(transaction);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Returns a single transaction.</summary>
    /// <param name="id">Transaction ID.</param>
    /// <response code="200">The requested transaction.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetTransactionById(int id)
    {
        var transaction = await _context.Transactions.FindAsync(id);
        if(transaction == null)
        {
            return NotFound();
        }
        return Ok(TransactionResponse.From(transaction));
    }
    /// <summary>Returns the transactions of all users.</summary>
    /// <response code="200">List of transactions.</response>
    [HttpGet]
    public async Task<IActionResult> GetTransactions()
    {
        var transactions = await _context.Transactions.AsNoTracking().ToListAsync();
        return Ok(transactions.Select(TransactionResponse.From));
    }
    /// <summary>Returns a user's transactions, optionally filtered.</summary>
    /// <remarks>Filters can be combined. The list is empty when nothing matches or the user does not exist.</remarks>
    /// <param name="userId">User ID.</param>
    /// <param name="date">Day of the transaction, in UTC.</param>
    /// <param name="min">Minimum amount, inclusive.</param>
    /// <param name="max">Maximum amount, inclusive.</param>
    /// <param name="categoryId">Category ID.</param>
    /// <response code="200">List of matching transactions.</response>
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetTransactionByUserFilter(int userId, [FromQuery] DateTime? date, 
    [FromQuery] int? min, [FromQuery] int? max, [FromQuery] int? categoryId)
    {
        var query = _context.Transactions.AsNoTracking().Where(t => t.UserId == userId);

        if (date.HasValue)
        {
            var dayStart = ToUtc(date.Value).Date;
            var dayEnd = dayStart.AddDays(1);
            query = query.Where(t => t.Date >= dayStart && t.Date < dayEnd);
        }
        if (min.HasValue)
        {
            query = query.Where(t => t.Amount >= min);
        }
        if (max.HasValue)
        {
            query = query.Where(t => t.Amount <= max);
        }
        if (categoryId.HasValue)
        {
            query = query.Where(t => t.CategoryId == categoryId);
        }
        var transactions = await query.ToListAsync();
        return Ok(transactions.Select(TransactionResponse.From));
    }

    private async Task<IActionResult> SaveNewAsync(CreateTransactionRequest request, int categoryId)
    {
        var transaction = new Transaction
        {
            UserId = request.UserId,
            CategoryId = categoryId,
            Amount = request.Amount!.Value,
            Date = ToUtc(request.Date!.Value),
            Description = request.Description
        };
        _context.Transactions.Add(transaction);
        await _context.SaveChangesAsync();
        return Ok(TransactionResponse.From(transaction));
    }

    private ObjectResult ManualChoiceRequired(int statusCode, string detail, IEnumerable<Category> categories)
    {
        var problem = ProblemDetailsFactory.CreateProblemDetails(HttpContext, statusCode, detail: detail);
        problem.Extensions["categories"] = categories.Select(CategoryResponse.From).ToList();
        return StatusCode(statusCode, problem);
    }

    // Npgsql only writes UTC dates to timestamptz. A date without a time zone is treated as UTC.
    private static DateTime ToUtc(DateTime date) => date.Kind == DateTimeKind.Unspecified
        ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
        : date.ToUniversalTime();
}
