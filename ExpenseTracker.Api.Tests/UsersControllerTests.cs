using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Dtos;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class UsersControllerTests(ApiFixture api)
{
    [Fact]
    public async Task Post_ZwracaUzytkownikaBezHasla()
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
    public async Task GetPoId_ZwracaUzytkownikaBezHasla()
    {
        var id = await api.CreateUserAsync();

        var json = await api.Client.GetStringAsync($"/api/users/{id}");

        Assert.Contains($"\"id\":{id},", json);
        AssertNoPassword(json);
    }

    [Fact]
    public async Task GetLista_ZawieraUzytkownikaBezHasla()
    {
        var id = await api.CreateUserAsync();

        var json = await api.Client.GetStringAsync("/api/users");

        Assert.Contains($"\"id\":{id},", json);
        AssertNoPassword(json);
    }

    [Fact]
    public async Task GetPoId_NieistniejacyUzytkownik_Zwraca404()
    {
        var response = await api.Client.GetAsync("/api/users/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static void AssertNoPassword(string json)
    {
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("sekret", json);
    }
}
