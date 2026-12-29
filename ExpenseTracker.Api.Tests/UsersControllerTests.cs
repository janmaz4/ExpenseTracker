using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class UsersControllerTests(ApiFixture api)
{
    [Fact]
    public async Task Post_ReturnsUserWithoutPassword()
    {
        var response = await api.Client.PostAsJsonAsync("/api/users",
            new { email = "jan@example.com", username = "jan", passwordHash = "sekret" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoPassword(await response.Content.ReadAsStringAsync());
        var user = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.True(user!.Id > 0);
        Assert.Equal("jan@example.com", user.Email);
        Assert.Equal("jan", user.Username);
    }

    [Fact]
    public async Task Post_IgnoresIdAndTransactions()
    {
        var response = await api.Client.PostAsJsonAsync("/api/users", new
        {
            id = 888888,
            email = "jan@example.com",
            username = "jan",
            passwordHash = "sekret",
            transactions = new[] { new { amount = 10, date = "2026-12-22T10:00:00Z", description = "Food" } }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<UserResponse>();
        Assert.NotEqual(888888, user!.Id);
        Assert.Equal("[]", await api.Client.GetStringAsync($"/api/transaction/user/{user.Id}"));
    }

    [Fact]
    public async Task GetById_ReturnsUserWithoutPassword()
    {
        var id = await api.CreateUserAsync();

        var json = await api.Client.GetStringAsync($"/api/users/{id}");

        Assert.Contains($"\"id\":{id},", json);
        AssertNoPassword(json);
    }

    [Fact]
    public async Task GetAll_ContainsUserWithoutPassword()
    {
        var id = await api.CreateUserAsync();

        var json = await api.Client.GetStringAsync("/api/users");

        Assert.Contains($"\"id\":{id},", json);
        AssertNoPassword(json);
    }

    [Fact]
    public async Task GetById_UnknownUser_Returns404()
    {
        var response = await api.Client.GetAsync("/api/users/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static void AssertNoPassword(string json)
    {
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sekret", json);
    }

    [Fact]
    public async Task Put_UpdatesUserWithoutExposingPassword()
    {
        var id = await api.CreateUserAsync();

        var response = await api.Client.PutAsJsonAsync($"/api/users/{id}",
            new { email = "new@example.com", username = "new" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertNoPassword(await response.Content.ReadAsStringAsync());
        var saved = await api.Client.GetFromJsonAsync<UserResponse>($"/api/users/{id}");
        Assert.Equal("new@example.com", saved!.Email);
        Assert.Equal("new", saved.Username);
    }

    [Fact]
    public async Task Put_EmptyFields_Returns400()
    {
        var id = await api.CreateUserAsync();
        var response = await api.Client.PutAsJsonAsync($"/api/users/{id}", new { email = "", username = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Put_UnknownUser_Returns404()
    {
        var response = await api.Client.PutAsJsonAsync("/api/users/999999", new { email = "a@example.com", username = "a" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesUserAndOnlyTheirData()
    {
        var deletedUser = await api.CreateUserAsync();
        var keptUser = await api.CreateUserAsync();
        var deletedCategory = await api.CreateCategoryAsync(deletedUser);
        var keptCategory = await api.CreateCategoryAsync(keptUser);
        var deletedTransaction = await api.CreateTransactionAsync(deletedUser, deletedCategory);
        var keptTransaction = await api.CreateTransactionAsync(keptUser, keptCategory);

        var response = await api.Client.DeleteAsync($"/api/users/{deletedUser}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync($"/api/users/{deletedUser}"));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync($"/api/transaction/{deletedTransaction}"));
        Assert.Equal(HttpStatusCode.NotFound, await GetStatusAsync($"/api/categories/{deletedCategory}"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync($"/api/users/{keptUser}"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync($"/api/categories/{keptCategory}"));
        Assert.Equal(HttpStatusCode.OK, await GetStatusAsync($"/api/transaction/{keptTransaction}"));
    }

    [Fact]
    public async Task Delete_UnknownUser_Returns404()
    {
        var response = await api.Client.DeleteAsync("/api/users/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HttpStatusCode> GetStatusAsync(string url) => (await api.Client.GetAsync(url)).StatusCode;
}
