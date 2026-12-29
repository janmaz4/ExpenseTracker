using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class TransactionControllerTests(ApiFixture api) : IAsyncLifetime
{
    private const string Url = "/api/transaction";
    private int _userId;
    private int _categoryId;

    // Each test has its own user, so tests do not see each other's transactions.
    public async Task InitializeAsync()
    {
        _userId = await api.CreateUserAsync();
        _categoryId = await api.CreateCategoryAsync(_userId);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Post_SavesTransaction()
    {
        var created = await AddAsync(42.50m, "2026-12-22T10:00:00Z", "Zakupy");

        var saved = await api.Client.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}");

        Assert.Equal(new TransactionResponse(created.Id, _userId, _categoryId, 42.50m,
            new DateTime(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc), "Zakupy"), saved);
    }

    [Theory]
    [InlineData("2026-12-22T10:00:00Z", "2026-12-22T10:00:00Z")]
    [InlineData("2026-12-22T10:00:00", "2026-12-22T10:00:00Z")]
    [InlineData("2026-12-22", "2026-12-22T00:00:00Z")]
    [InlineData("2026-12-22T00:30:00+01:00", "2026-12-21T23:30:00Z")]
    public async Task Post_StoresDateInUtc(string sent, string expected)
    {
        var created = await AddAsync(1, sent);

        var json = await api.Client.GetStringAsync($"{Url}/{created.Id}");

        Assert.Contains($"\"date\":\"{expected}\"", json);
    }

    [Fact]
    public async Task Post_UnknownUser_Returns400()
    {
        var response = await PostAsync(new { userId = 999999, categoryId = _categoryId, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "UserId");
    }

    [Fact]
    public async Task Post_UnknownCategory_Returns400()
    {
        var response = await PostAsync(new { userId = _userId, categoryId = 999999, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    [Fact]
    public async Task Post_MissingRequiredFields_Returns400()
    {
        var response = await PostAsync(new { });
        await AssertValidationErrorsAsync(response, "Amount", "CategoryId", "Date", "UserId");
    }

    [Fact]
    public async Task GetById_UnknownTransaction_Returns404()
    {
        var response = await api.Client.GetAsync($"{Url}/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_ContainsAddedTransaction()
    {
        var created = await AddAsync(1, "2026-12-22");

        var all = await api.Client.GetFromJsonAsync<List<TransactionResponse>>(Url);

        Assert.Contains(created, all!);
    }

    [Fact]
    public async Task GetByUser_ReturnsOnlyTheirTransactions()
    {
        var mine = await AddAsync(1, "2026-12-22");
        var otherUserId = await api.CreateUserAsync();
        await api.CreateTransactionAsync(otherUserId, await api.CreateCategoryAsync(otherUserId));

        Assert.Equal([mine.Id], await GetIdsAsync());
    }

    [Fact]
    public async Task DateFilter_CoversExactlyOneDay()
    {
        await AddAsync(1, "2026-12-21T23:59:59Z");
        var start = await AddAsync(1, "2026-12-22T00:00:00Z");
        var end = await AddAsync(1, "2026-12-22T23:59:59Z");
        await AddAsync(1, "2026-12-23T00:00:00Z");

        Assert.Equal([start.Id, end.Id], await GetIdsAsync("?date=2026-12-22"));
    }

    [Theory]
    [InlineData("?min=20", new[] { 20, 30 })]
    [InlineData("?max=20", new[] { 10, 20 })]
    [InlineData("?min=15&max=25", new[] { 20 })]
    public async Task AmountFilter_IncludesBounds(string query, int[] expected)
    {
        foreach (var amount in new[] { 10, 20, 30 })
        {
            await AddAsync(amount, "2026-12-22");
        }

        var transactions = await GetForUserAsync(query);

        Assert.Equal(expected, transactions.Select(t => (int)t.Amount).Order());
    }

    [Fact]
    public async Task CategoryFilter_ReturnsOnlySelectedCategory()
    {
        var transport = await api.CreateCategoryAsync(_userId, "Transport");
        var food = await AddAsync(1, "2026-12-22");
        var ticket = await AddAsync(1, "2026-12-22", categoryId: transport);

        Assert.Equal([food.Id], await GetIdsAsync($"?categoryId={_categoryId}"));
        Assert.Equal([ticket.Id], await GetIdsAsync($"?categoryId={transport}"));
    }

    [Fact]
    public async Task CategoryFilter_CombinesWithOtherFilters()
    {
        var transport = await api.CreateCategoryAsync(_userId, "Transport");
        var expected = await AddAsync(50, "2026-12-22", categoryId: transport);
        await AddAsync(50, "2026-12-22");
        await AddAsync(5, "2026-12-22", categoryId: transport);
        await AddAsync(50, "2026-12-23", categoryId: transport);

        Assert.Equal([expected.Id], await GetIdsAsync($"?categoryId={transport}&date=2026-12-22&min=10"));
    }

    [Fact]
    public async Task CategoryFilter_NoTransactions_ReturnsEmptyList()
    {
        await AddAsync(1, "2026-12-22");

        Assert.Empty(await GetIdsAsync("?categoryId=999999"));
    }

    [Fact]
    public async Task Put_ChangesAllFieldsExceptOwner()
    {
        var created = await AddAsync(10, "2026-12-22", "Przed");
        var transport = await api.CreateCategoryAsync(_userId, "Transport");
        var otherUserId = await api.CreateUserAsync();

        var response = await PutAsync(created.Id, new
        {
            userId = otherUserId, categoryId = transport, amount = 99.99m,
            date = "2026-12-24T00:30:00+01:00", description = "Po"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new TransactionResponse(created.Id, _userId, transport, 99.99m,
            new DateTime(2026, 12, 23, 23, 30, 0, DateTimeKind.Utc), "Po");
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<TransactionResponse>());
        Assert.Equal(expected, await api.Client.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}"));
    }

    [Fact]
    public async Task Put_UnknownCategory_Returns400AndChangesNothing()
    {
        var created = await AddAsync(10, "2026-12-22", "Przed");

        var response = await PutAsync(created.Id,
            new { categoryId = 999999, amount = 99, date = "2026-12-24", description = "Po" });

        await AssertValidationErrorsAsync(response, "CategoryId");
        Assert.Equal(created, await api.Client.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}"));
    }

    [Fact]
    public async Task Put_MissingRequiredFields_Returns400()
    {
        var created = await AddAsync(10, "2026-12-22");
        await AssertValidationErrorsAsync(await PutAsync(created.Id, new { }), "Amount", "CategoryId", "Date");
    }

    [Fact]
    public async Task Put_UnknownTransaction_Returns404()
    {
        var response = await PutAsync(999999, new { categoryId = _categoryId, amount = 1, date = "2026-12-22" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesOnlySelectedTransaction()
    {
        var deleted = await AddAsync(1, "2026-12-22");
        var kept = await AddAsync(2, "2026-12-22");

        var response = await api.Client.DeleteAsync($"{Url}/{deleted.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([kept.Id], await GetIdsAsync());
    }

    [Fact]
    public async Task Delete_UnknownTransaction_Returns404()
    {
        var response = await api.Client.DeleteAsync($"{Url}/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_CategoryOfAnotherUser_Returns400()
    {
        var foreignCategory = await api.CreateCategoryAsync(await api.CreateUserAsync());
        var response = await PostAsync(new { userId = _userId, categoryId = foreignCategory, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    [Fact]
    public async Task Put_CategoryOfAnotherUser_Returns400()
    {
        var created = await AddAsync(1, "2026-12-22");
        var foreignCategory = await api.CreateCategoryAsync(await api.CreateUserAsync());
        var response = await PutAsync(created.Id, new { categoryId = foreignCategory, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    private Task<HttpResponseMessage> PutAsync(int id, object body) => api.Client.PutAsJsonAsync($"{Url}/{id}", body);

    private Task<HttpResponseMessage> PostAsync(object body) => api.Client.PostAsJsonAsync($"{Url}/manual", body);

    private async Task<TransactionResponse> AddAsync(decimal amount, string date, string description = "", int? categoryId = null)
    {
        var response = await PostAsync(new { userId = _userId, categoryId = categoryId ?? _categoryId, amount, date, description });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransactionResponse>())!;
    }

    private async Task<List<TransactionResponse>> GetForUserAsync(string query = "") =>
        (await api.Client.GetFromJsonAsync<List<TransactionResponse>>($"{Url}/user/{_userId}{query}"))!;

    private async Task<IEnumerable<int>> GetIdsAsync(string query = "") =>
        (await GetForUserAsync(query)).Select(t => t.Id).Order();

    private static async Task AssertValidationErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(fields, problem!.Errors.Keys.Order());
    }
}
