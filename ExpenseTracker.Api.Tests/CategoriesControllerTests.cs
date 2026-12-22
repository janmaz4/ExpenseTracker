using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class CategoriesControllerTests(ApiFixture api)
{
    [Fact]
    public async Task Post_SavesCategory()
    {
        var id = await api.CreateCategoryAsync(await api.CreateUserAsync(), "Transport");

        var category = await api.Client.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");

        Assert.Equal("Transport", category!.Name);
    }

    [Fact]
    public async Task GetAll_ContainsAddedCategories()
    {
        var first = await api.CreateCategoryAsync(await api.CreateUserAsync(), "Dom");
        var second = await api.CreateCategoryAsync(await api.CreateUserAsync(), "Zdrowie");

        var categories = await api.Client.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");

        Assert.Contains(categories!, c => c.Id == first && c.Name == "Dom");
        Assert.Contains(categories!, c => c.Id == second && c.Name == "Zdrowie");
    }

    [Fact]
    public async Task GetById_UnknownCategory_Returns404()
    {
        var response = await api.Client.GetAsync("/api/categories/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetByUser_ReturnsOnlyTheirCategories()
    {
        var firstUser = await api.CreateUserAsync();
        var secondUser = await api.CreateUserAsync();
        var first = await api.CreateCategoryAsync(firstUser, "Food");
        await api.CreateCategoryAsync(secondUser, "Food");

        var categories = await api.Client.GetFromJsonAsync<List<CategoryResponse>>($"/api/categories/user/{firstUser}");

        Assert.Equal([new CategoryResponse(first, firstUser, "Food")], categories);
    }

    [Fact]
    public async Task Post_UnknownUser_Returns400()
    {
        var response = await api.Client.PostAsJsonAsync("/api/categories", new { userId = 999999, name = "Food" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_EmptyName_Returns400()
    {
        var userId = await api.CreateUserAsync();
        var response = await api.Client.PostAsJsonAsync("/api/categories", new { userId, name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_RenamesCategory()
    {
        var id = await api.CreateCategoryAsync(await api.CreateUserAsync(), "Before");

        var response = await api.Client.PutAsJsonAsync($"/api/categories/{id}", new { name = "After" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await api.Client.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");
        Assert.Equal("After", saved!.Name);
    }

    [Fact]
    public async Task Put_EmptyName_Returns400()
    {
        var id = await api.CreateCategoryAsync(await api.CreateUserAsync());
        var response = await api.Client.PutAsJsonAsync($"/api/categories/{id}", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_UnknownCategory_Returns404()
    {
        var response = await api.Client.PutAsJsonAsync("/api/categories/999999", new { name = "After" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesUnusedCategory()
    {
        var id = await api.CreateCategoryAsync(await api.CreateUserAsync());

        var response = await api.Client.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await api.Client.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_CategoryInUse_Returns409AndKeepsIt()
    {
        var userId = await api.CreateUserAsync();
        var id = await api.CreateCategoryAsync(userId);
        await api.CreateTransactionAsync(userId, id);

        var response = await api.Client.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await api.Client.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownCategory_Returns404()
    {
        var response = await api.Client.DeleteAsync("/api/categories/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
