using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class UsersControllerTests(ApiFixture api)
{
    private const string Url = "/api/users/me";

    [Fact]
    public async Task Get_ReturnsLoggedInUserWithoutPassword()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var user = await api.CreateUserAsync(email);

        var json = await user.GetStringAsync(Url);

        Assert.Contains($"\"email\":\"{email}\"", json);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Put_UpdatesUserAndKeepsPassword()
    {
        var user = await api.CreateUserAsync();
        var email = $"{Guid.NewGuid():N}@example.com";

        var response = await user.PutAsJsonAsync(Url, new { email = email.ToUpperInvariant(), username = "new" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await user.GetFromJsonAsync<UserResponse>(Url);
        Assert.Equal((email, "new"), (saved!.Email, saved.Username));
        var login = await api.Client.PostAsJsonAsync("/api/auth/login", new { email, password = ApiFixture.Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Put_OwnUnchangedEmail_IsAccepted()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        var user = await api.CreateUserAsync(email);
        var response = await user.PutAsJsonAsync(Url, new { email, username = "new" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Put_TakenEmail_Returns409()
    {
        var email = $"{Guid.NewGuid():N}@example.com";
        await api.CreateUserAsync(email);
        var user = await api.CreateUserAsync();
        var response = await user.PutAsJsonAsync(Url, new { email, username = "new" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Put_EmptyFields_Returns400()
    {
        var user = await api.CreateUserAsync();
        var response = await user.PutAsJsonAsync(Url, new { email = "", username = "" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesOnlyOwnDataAndInvalidatesToken()
    {
        var deleted = await api.CreateUserAsync();
        var kept = await api.CreateUserAsync();
        await ApiFixture.CreateTransactionAsync(deleted, await ApiFixture.CreateCategoryAsync(deleted));
        var keptCategory = await ApiFixture.CreateCategoryAsync(kept);
        var keptTransaction = await ApiFixture.CreateTransactionAsync(kept, keptCategory);

        var response = await deleted.DeleteAsync(Url);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await deleted.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await kept.GetAsync($"/api/categories/{keptCategory}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await kept.GetAsync($"/api/transaction/{keptTransaction}")).StatusCode);
    }
}
