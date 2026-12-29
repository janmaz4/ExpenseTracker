using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class TransactionControllerTests(ApiFixture api) : IAsyncLifetime
{
    private const string Url = "/api/transaction";
    private HttpClient _user = null!;
    private int _userId;
    private int _categoryId;

    // Each test has its own user, so tests do not see each other's transactions.
    public async Task InitializeAsync()
    {
        _user = await api.CreateUserAsync();
        _userId = (await _user.GetFromJsonAsync<UserResponse>("/api/users/me"))!.Id;
        _categoryId = await ApiFixture.CreateCategoryAsync(_user);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Post_SavesTransaction()
    {
        var created = await AddAsync(42.50m, "2026-12-22T10:00:00Z", "Zakupy");

        var saved = await _user.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}");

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

        var json = await _user.GetStringAsync($"{Url}/{created.Id}");

        Assert.Contains($"\"date\":\"{expected}\"", json);
    }

    [Fact]
    public async Task Post_IgnoresGivenUserId()
    {
        var response = await PostAsync(new { userId = 999999, categoryId = _categoryId, amount = 1, date = "2026-12-22" });
        var created = await response.Content.ReadFromJsonAsync<TransactionResponse>();
        Assert.Equal(_userId, created!.UserId);
    }

    [Fact]
    public async Task TransactionOfAnotherUser_IsNotAccessible()
    {
        var created = await AddAsync(10, "2026-12-22");
        var other = await api.CreateUserAsync();
        var body = new { categoryId = await ApiFixture.CreateCategoryAsync(other), amount = 1, date = "2026-12-22" };

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"{Url}/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"{Url}/{created.Id}", body)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"{Url}/{created.Id}")).StatusCode);
        Assert.Equal(created, await _user.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}"));
    }

    [Fact]
    public async Task Post_UnknownCategory_Returns400()
    {
        var response = await PostAsync(new { categoryId = 999999, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    [Fact]
    public async Task Post_MissingRequiredFields_Returns400()
    {
        var response = await PostAsync(new { });
        await AssertValidationErrorsAsync(response, "Amount", "CategoryId", "Date");
    }

    [Fact]
    public async Task GetById_UnknownTransaction_Returns404()
    {
        var response = await _user.GetAsync($"{Url}/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyOwnTransactions()
    {
        var mine = await AddAsync(1, "2026-12-22");
        var other = await api.CreateUserAsync();
        await ApiFixture.CreateTransactionAsync(other, await ApiFixture.CreateCategoryAsync(other));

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
    [InlineData("?from=2026-12-22&to=2026-12-23", new[] { 2, 3 })]
    [InlineData("?from=2026-12-23", new[] { 3, 4 })]
    [InlineData("?to=2026-12-21", new[] { 1 })]
    public async Task PeriodFilter_IncludesWholeFirstAndLastDay(string query, int[] expected)
    {
        await AddAsync(1, "2026-12-21T23:59:59Z");
        await AddAsync(2, "2026-12-22T00:00:00Z");
        await AddAsync(3, "2026-12-23T23:59:59Z");
        await AddAsync(4, "2026-12-24T00:00:00Z");

        var transactions = await GetForUserAsync(query);

        Assert.Equal(expected, transactions.Select(t => (int)t.Amount).Order());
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
        var transport = await ApiFixture.CreateCategoryAsync(_user, "Transport");
        var food = await AddAsync(1, "2026-12-22");
        var ticket = await AddAsync(1, "2026-12-22", categoryId: transport);

        Assert.Equal([food.Id], await GetIdsAsync($"?categoryId={_categoryId}"));
        Assert.Equal([ticket.Id], await GetIdsAsync($"?categoryId={transport}"));
    }

    [Fact]
    public async Task CategoryFilter_CombinesWithOtherFilters()
    {
        var transport = await ApiFixture.CreateCategoryAsync(_user, "Transport");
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
        var transport = await ApiFixture.CreateCategoryAsync(_user, "Transport");

        var response = await PutAsync(created.Id, new
        {
            userId = _userId + 1, categoryId = transport, amount = 99.99m,
            date = "2026-12-24T00:30:00+01:00", description = "Po"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var expected = new TransactionResponse(created.Id, _userId, transport, 99.99m,
            new DateTime(2026, 12, 23, 23, 30, 0, DateTimeKind.Utc), "Po");
        Assert.Equal(expected, await response.Content.ReadFromJsonAsync<TransactionResponse>());
        Assert.Equal(expected, await _user.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}"));
    }

    [Fact]
    public async Task Put_UnknownCategory_Returns400AndChangesNothing()
    {
        var created = await AddAsync(10, "2026-12-22", "Przed");

        var response = await PutAsync(created.Id,
            new { categoryId = 999999, amount = 99, date = "2026-12-24", description = "Po" });

        await AssertValidationErrorsAsync(response, "CategoryId");
        Assert.Equal(created, await _user.GetFromJsonAsync<TransactionResponse>($"{Url}/{created.Id}"));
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

        var response = await _user.DeleteAsync($"{Url}/{deleted.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal([kept.Id], await GetIdsAsync());
    }

    [Fact]
    public async Task Delete_UnknownTransaction_Returns404()
    {
        var response = await _user.DeleteAsync($"{Url}/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Post_CategoryOfAnotherUser_Returns400()
    {
        var foreignCategory = await ApiFixture.CreateCategoryAsync(await api.CreateUserAsync());
        var response = await PostAsync(new { categoryId = foreignCategory, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    [Fact]
    public async Task Put_CategoryOfAnotherUser_Returns400()
    {
        var created = await AddAsync(1, "2026-12-22");
        var foreignCategory = await ApiFixture.CreateCategoryAsync(await api.CreateUserAsync());
        var response = await PutAsync(created.Id, new { categoryId = foreignCategory, amount = 1, date = "2026-12-22" });
        await AssertValidationErrorsAsync(response, "CategoryId");
    }

    private Task<HttpResponseMessage> PutAsync(int id, object body) => _user.PutAsJsonAsync($"{Url}/{id}", body);

    private Task<HttpResponseMessage> PostAsync(object body) => _user.PostAsJsonAsync($"{Url}/manual", body);

    private async Task<TransactionResponse> AddAsync(decimal amount, string date, string description = "", int? categoryId = null)
    {
        var response = await PostAsync(new { categoryId = categoryId ?? _categoryId, amount, date, description });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransactionResponse>())!;
    }

    private async Task<List<TransactionResponse>> GetForUserAsync(string query = "") =>
        (await _user.GetFromJsonAsync<List<TransactionResponse>>($"{Url}{query}"))!;

    private async Task<IEnumerable<int>> GetIdsAsync(string query = "") =>
        (await GetForUserAsync(query)).Select(t => t.Id).Order();

    private static async Task AssertValidationErrorsAsync(HttpResponseMessage response, params string[] fields)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(fields, problem!.Errors.Keys.Order());
    }
}
