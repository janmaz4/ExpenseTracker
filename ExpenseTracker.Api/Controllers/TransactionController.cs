using Microsoft.AspNetCore.Mvc;
using ExpenseTracker.Api.Auth;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Creates, reads, updates and deletes transactions.</summary>
[ApiController]
[Route("api/[controller]")]
public class TransactionController(AppDbContext context, TransactionClassifier classifier, ILogger<TransactionController> logger)
    : ControllerBase
{
    /// <summary>Adds a transaction. AI chooses one of the user's categories from the description.</summary>
    /// <remarks>
    /// The date is stored in UTC. A date without a time zone is treated as UTC.
    /// On 422 and 503 nothing is saved and the response lists the user's <c>categories</c>:
    /// ask the user to choose one and send the transaction to <c>POST /api/transaction/manual</c>.
    /// </remarks>
    /// <param name="request">Data for a new transaction.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="200">The saved transaction.</response>
    /// <response code="400">A required field is missing, or the user has too few categories.</response>
    /// <response code="422">AI could not settle on a category. The user has to choose one.</response>
    /// <response code="503">The AI service is unavailable. The user has to choose a category.</response>
    [HttpPost]
    public async Task<IActionResult> AddTransaction([FromBody] TransactionRequest request, CancellationToken cancellationToken)
    {
        var categories = await GetDistinctCategoriesAsync(cancellationToken);
        if (!CanClassify(request, categories))
        {
            return ValidationProblem(ModelState);
        }

        try
        {
            var category = await classifier.ClassifyAsync(request.Description, categories, cancellationToken);
            return category == null
                ? ManualChoiceRequired(StatusCodes.Status422UnprocessableEntity,
                    "Could not choose a category automatically. Choose a category manually.", categories)
                : await SaveNewAsync(request, category.Id);
        }
        catch (AiUnavailableException e)
        {
            logger.LogError(e, "Could not classify a transaction.");
            return ManualChoiceRequired(StatusCodes.Status503ServiceUnavailable,
                "Automatic categorization is unavailable. Choose a category manually.", categories);
        }
    }

    /// <summary>Adds a transaction with a category chosen by the user, without using AI.</summary>
    /// <remarks>Meant for when automatic categorization returned 422 or 503. Dates work as in <c>POST /api/transaction</c>.</remarks>
    /// <param name="request">Data for a new transaction.</param>
    /// <response code="200">The saved transaction.</response>
    /// <response code="400">A required field is missing, or the category does not belong to the user.</response>
    [HttpPost("manual")]
    public async Task<IActionResult> AddTransactionManually([FromBody] CategorizedTransactionRequest request)
    {
        if (!await IsOwnCategoryAsync(request.CategoryId))
        {
            return InvalidCategory();
        }
        return await SaveNewAsync(request, request.CategoryId!.Value);
    }

    /// <summary>Replaces the data of a transaction.</summary>
    /// <remarks>Requires the whole transaction: an omitted description is cleared. The owner cannot be changed.</remarks>
    /// <param name="id">Transaction ID.</param>
    /// <param name="request">New transaction data.</param>
    /// <response code="200">The updated transaction.</response>
    /// <response code="400">A required field is missing, or the category does not belong to the user.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTransaction(int id, [FromBody] CategorizedTransactionRequest request)
    {
        var transaction = await FindOwnAsync(id);
        if (transaction == null)
        {
            return NotFound();
        }
        if (!await IsOwnCategoryAsync(request.CategoryId))
        {
            return InvalidCategory();
        }

        return await SaveAsync(transaction, request, request.CategoryId!.Value);
    }

    /// <summary>Permanently deletes a transaction.</summary>
    /// <param name="id">Transaction ID.</param>
    /// <response code="204">The transaction was deleted.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTransaction(int id)
    {
        var transaction = await FindOwnAsync(id);
        if (transaction == null)
        {
            return NotFound();
        }
        context.Transactions.Remove(transaction);
        await context.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Returns a single transaction.</summary>
    /// <param name="id">Transaction ID.</param>
    /// <response code="200">The requested transaction.</response>
    /// <response code="404">The transaction does not exist.</response>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetTransactionById(int id)
    {
        var transaction = await FindOwnAsync(id);
        if (transaction == null)
        {
            return NotFound();
        }
        return Ok(TransactionResponse.From(transaction));
    }

    /// <summary>Returns the transactions of the logged-in user, optionally filtered.</summary>
    /// <remarks>Filters can be combined. The list is empty when nothing matches.</remarks>
    /// <param name="date">Day of the transaction, in UTC.</param>
    /// <param name="from">First day of the period, in UTC.</param>
    /// <param name="to">Last day of the period, in UTC, inclusive.</param>
    /// <param name="min">Minimum amount, inclusive.</param>
    /// <param name="max">Maximum amount, inclusive.</param>
    /// <param name="categoryId">Category ID.</param>
    /// <response code="200">List of matching transactions.</response>
    [HttpGet]
    public async Task<IActionResult> GetTransactions([FromQuery] DateTime? date, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int? min, [FromQuery] int? max, [FromQuery] int? categoryId)
    {
        var userId = User.GetUserId();
        var query = context.Transactions.AsNoTracking().Where(t => t.UserId == userId);
        query = FilterByPeriod(query, from, to);
        var transactions = await Filter(query, date, min, max, categoryId).ToListAsync();
        return Ok(transactions.Select(TransactionResponse.From));
    }

    private static IQueryable<Transaction> FilterByPeriod(IQueryable<Transaction> query, DateOnly? from, DateOnly? to)
    {
        if (from.HasValue)
        {
            var start = from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.Date >= start);
        }
        if (to.HasValue && to < DateOnly.MaxValue)
        {
            var end = to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.Date < end);
        }
        return query;
    }

    private static IQueryable<Transaction> Filter(IQueryable<Transaction> query, DateTime? date, int? min, int? max, int? categoryId)
    {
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
        return query;
    }

    // AI chooses by name, so of categories with the same name only the oldest one is used.
    private async Task<List<Category>> GetDistinctCategoriesAsync(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var categories = await context.Category.AsNoTracking()
            .Where(c => c.UserId == userId).OrderBy(c => c.Id).ToListAsync(cancellationToken);
        return categories.DistinctBy(c => c.Name).ToList();
    }

    // Adds an error to ModelState for everything that AI is missing.
    private bool CanClassify(TransactionRequest request, List<Category> categories)
    {
        if (string.IsNullOrWhiteSpace(request.Description))
        {
            ModelState.AddModelError(nameof(request.Description), "A description is required to choose a category.");
        }
        if (categories.Count < TransactionClassifier.MinCategories)
        {
            ModelState.AddModelError("Categories",
                $"Add a category first: at least {TransactionClassifier.MinCategories} different categories are required.");
        }
        return ModelState.IsValid;
    }

    // Returns null also for a transaction of another user, so that its existence is not revealed.
    private Task<Transaction?> FindOwnAsync(int id)
    {
        var userId = User.GetUserId();
        return context.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId);
    }

    private Task<bool> IsOwnCategoryAsync(int? categoryId)
    {
        var userId = User.GetUserId();
        return context.Category.AnyAsync(c => c.Id == categoryId && c.UserId == userId);
    }

    private ActionResult InvalidCategory()
    {
        ModelState.AddModelError(nameof(CategorizedTransactionRequest.CategoryId),
            "The category does not exist or belongs to another user.");
        return ValidationProblem(ModelState);
    }

    private Task<IActionResult> SaveNewAsync(TransactionRequest request, int categoryId)
    {
        var transaction = new Transaction { UserId = User.GetUserId() };
        context.Transactions.Add(transaction);
        return SaveAsync(transaction, request, categoryId);
    }

    private async Task<IActionResult> SaveAsync(Transaction transaction, TransactionRequest request, int categoryId)
    {
        transaction.CategoryId = categoryId;
        transaction.Amount = request.Amount!.Value;
        transaction.Date = ToUtc(request.Date!.Value);
        transaction.Description = request.Description;
        await context.SaveChangesAsync();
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
