using System.Net;
using System.Net.Http.Json;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class CategoriesControllerTests(ApiFixture api)
{
    [Fact]
    public async Task Post_ZapisujeKategorie()
    {
        var id = await api.CreateCategoryAsync("Transport");

        var category = await api.Client.GetFromJsonAsync<Category>($"/api/categories/{id}");

        Assert.Equal("Transport", category!.Name);
    }

    [Fact]
    public async Task GetLista_ZawieraDodaneKategorie()
    {
        var first = await api.CreateCategoryAsync("Dom");
        var second = await api.CreateCategoryAsync("Zdrowie");

        var categories = await api.Client.GetFromJsonAsync<List<Category>>("/api/categories");

        Assert.Contains(categories!, c => c.Id == first && c.Name == "Dom");
        Assert.Contains(categories!, c => c.Id == second && c.Name == "Zdrowie");
    }

    [Fact]
    public async Task GetPoId_NieistniejacaKategoria_Zwraca404()
    {
        var response = await api.Client.GetAsync("/api/categories/999999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
