using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ExpenseTracker.Api.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class TransactionClassificationTests(ApiFixture api) : IAsyncLifetime
{
    private int _userId;
    private readonly Dictionary<string, int> _categories = [];

    public async Task InitializeAsync()
    {
        api.Ai.Reset();
        _userId = await api.CreateUserAsync();
        foreach (var name in new[] { "Food", "Transport", "Bills" })
        {
            _categories[name] = await api.CreateCategoryAsync(_userId, name);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task TwoMatchingAnswers_AreAccepted()
    {
        api.Ai.Reset("Transport", "Transport");

        await AssertSavedAsync(await PostAsync(), "Transport");

        Assert.Equal(2, api.Ai.Requests.Count);
        foreach (var request in api.Ai.Requests)
        {
            Assert.Equal("openai/gpt-oss-120b", request.GetProperty("model").GetString());
            var format = request.GetProperty("response_format");
            Assert.Equal("json_schema", format.GetProperty("type").GetString());
            var allowed = format.GetProperty("json_schema").GetProperty("schema").GetProperty("properties")
                .GetProperty("category").GetProperty("enum").EnumerateArray().Select(e => e.GetString()!);
            Assert.Equal(_categories.Keys.Order(), allowed.Order());
        }
    }

    [Theory]
    [InlineData("Food")]
    [InlineData("Transport")]
    public async Task DifferentAnswers_ThirdOneDecides(string third)
    {
        api.Ai.Reset("Food", "Transport", third);

        await AssertSavedAsync(await PostAsync(), third);

        Assert.Equal(3, api.Ai.Requests.Count);
    }

    [Fact]
    public async Task InvalidAnswers_AreNotCounted()
    {
        api.Ai.Reset("Unknown", "Food");
        api.Ai.EnqueueRaw("{\"category\":\"Food\"}");
        await AssertSavedAsync(await PostAsync(), "Food");
    }

    [Theory]
    [InlineData("{\"category\":\"Bills\"}")]
    [InlineData("not json")]
    public async Task NoAgreement_Returns422AndSavesNothing(string third)
    {
        api.Ai.Reset("Food", "Transport");
        api.Ai.EnqueueRaw(third);
        await AssertNotSavedAsync(await PostAsync(), HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task InvalidAnswersOnly_Return422()
    {
        api.Ai.Reset("Unknown", "Unknown", "Unknown");
        await AssertNotSavedAsync(await PostAsync(), HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task AiFailure_Returns503AndSavesNothing()
    {
        api.Ai.Status = HttpStatusCode.TooManyRequests;
        await AssertNotSavedAsync(await PostAsync(), HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task FewerThanThreeDifferentCategories_Returns400WithoutAskingAi()
    {
        var userId = await api.CreateUserAsync();
        foreach (var name in new[] { "Food", "Food", "Transport" })
        {
            await api.CreateCategoryAsync(userId, name);
        }
        await AssertErrorAsync(await PostAsync(userId: userId), "Categories");
    }

    [Fact]
    public async Task MissingDescription_Returns400WithoutAskingAi() =>
        await AssertErrorAsync(await PostAsync(description: " "), "Description");

    [Fact]
    public async Task UnknownUser_Returns400WithoutAskingAi() =>
        await AssertErrorAsync(await PostAsync(userId: 999999), "UserId");

    [Fact]
    public async Task GivenCategory_IsIgnored()
    {
        api.Ai.Reset("Food", "Food");
        await AssertSavedAsync(await PostAsync(categoryId: _categories["Bills"]), "Food");
    }

    [Fact]
    public async Task ManualChoice_SavesWithoutAskingAi()
    {
        api.Ai.Status = HttpStatusCode.ServiceUnavailable;
        var response = await PostAsync(categoryId: _categories["Bills"], url: "/api/transaction/manual");
        await AssertSavedAsync(response, "Bills");
        Assert.Empty(api.Ai.Requests);
    }

    private Task<HttpResponseMessage> PostAsync(int? userId = null, string description = "Uber", int? categoryId = null,
        string url = "/api/transaction") =>
        api.Client.PostAsJsonAsync(url,
            new { userId = userId ?? _userId, categoryId, amount = 20, date = "2026-12-29", description });

    private async Task AssertSavedAsync(HttpResponseMessage response, string category)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TransactionResponse>();
        Assert.Equal(_categories[category], created!.CategoryId);
        Assert.Equal(created, await api.Client.GetFromJsonAsync<TransactionResponse>($"/api/transaction/{created.Id}"));
    }

    private async Task AssertNotSavedAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        // The response lists the categories, so the user can be asked to choose one.
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        var offered = problem.GetProperty("categories").Deserialize<List<CategoryResponse>>(JsonSerializerOptions.Web)!;
        Assert.Equal(_categories, offered.ToDictionary(c => c.Name, c => c.Id));
        Assert.Empty((await api.Client.GetFromJsonAsync<List<TransactionResponse>>($"/api/transaction/user/{_userId}"))!);
    }

    private async Task AssertErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal([field], problem!.Errors.Keys);
        Assert.Empty(api.Ai.Requests);
    }
}
