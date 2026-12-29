using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class CategoriesControllerTests(ApiFixture api) : IAsyncLifetime
{
    private HttpClient _user = null!;

    public async Task InitializeAsync() => _user = await api.CreateUserAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Post_SavesCategory()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user, "Transport");

        var category = await _user.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");

        Assert.Equal("Transport", category!.Name);
    }

    [Fact]
    public async Task GetAll_ReturnsOnlyOwnCategories()
    {
        var first = await ApiFixture.CreateCategoryAsync(_user, "Dom");
        var second = await ApiFixture.CreateCategoryAsync(_user, "Zdrowie");
        await ApiFixture.CreateCategoryAsync(await api.CreateUserAsync(), "Dom");

        var categories = await _user.GetFromJsonAsync<List<CategoryResponse>>("/api/categories");

        Assert.Equal([(first, "Dom"), (second, "Zdrowie")], categories!.Select(c => (c.Id, c.Name)).Order());
    }

    [Fact]
    public async Task GetById_UnknownCategory_Returns404()
    {
        var response = await _user.GetAsync("/api/categories/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CategoryOfAnotherUser_IsNotAccessible()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user);
        var other = await api.CreateUserAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/categories/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync($"/api/categories/{id}", new { name = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync($"/api/categories/{id}")).StatusCode);
        var saved = await _user.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");
        Assert.Equal("Food", saved!.Name);
    }

    [Fact]
    public async Task Post_EmptyName_Returns400()
    {
        var response = await _user.PostAsJsonAsync("/api/categories", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_RenamesCategory()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user, "Before");

        var response = await _user.PutAsJsonAsync($"/api/categories/{id}", new { name = "After" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await _user.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");
        Assert.Equal("After", saved!.Name);
    }

    [Fact]
    public async Task Colors_AreUniqueByDefaultAndCanBeChanged()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user, "Food");
        await ApiFixture.CreateCategoryAsync(_user, "Transport");
        var colors = (await _user.GetFromJsonAsync<List<CategoryResponse>>("/api/categories"))!.Select(c => c.Color).ToList();
        Assert.Equal(2, colors.Distinct().Count());

        await _user.PutAsJsonAsync($"/api/categories/{id}", new { name = "Food", color = "#ABCDEF" });
        await _user.PutAsJsonAsync($"/api/categories/{id}", new { name = "Groceries" });

        var saved = await _user.GetFromJsonAsync<CategoryResponse>($"/api/categories/{id}");
        Assert.Equal(("Groceries", "#abcdef"), (saved!.Name, saved.Color));
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#12345")]
    public async Task Post_InvalidColor_Returns400(string color)
    {
        var response = await _user.PostAsJsonAsync("/api/categories", new { name = "Food", color });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_EmptyName_Returns400()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user);
        var response = await _user.PutAsJsonAsync($"/api/categories/{id}", new { name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_UnknownCategory_Returns404()
    {
        var response = await _user.PutAsJsonAsync("/api/categories/999999", new { name = "After" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesUnusedCategory()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user);

        var response = await _user.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _user.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_CategoryInUse_Returns409AndKeepsIt()
    {
        var id = await ApiFixture.CreateCategoryAsync(_user);
        await ApiFixture.CreateTransactionAsync(_user, id);

        var response = await _user.DeleteAsync($"/api/categories/{id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _user.GetAsync($"/api/categories/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_UnknownCategory_Returns404()
    {
        var response = await _user.DeleteAsync("/api/categories/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
