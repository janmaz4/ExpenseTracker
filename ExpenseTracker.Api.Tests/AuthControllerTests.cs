using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace ExpenseTracker.Api.Tests;

[Collection("Api")]
public class AuthControllerTests(ApiFixture api)
{
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task Register_StoresHashAndDoesNotExposeIt()
    {
        var response = await RegisterAsync(_email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("password", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        using var scope = api.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.Email == _email);
        Assert.NotEmpty(user.PasswordHash);
        Assert.DoesNotContain(ApiFixture.Password, user.PasswordHash);
    }

    [Fact]
    public async Task Register_TakenEmailInDifferentCase_Returns409()
    {
        await RegisterAsync(_email);
        Assert.Equal(HttpStatusCode.Conflict, (await RegisterAsync(_email.ToUpperInvariant())).StatusCode);
    }

    [Fact]
    public async Task Register_SameEmailAtTheSameTime_CreatesOneAccount()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => RegisterAsync(_email)));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Equal(4, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Theory]
    [InlineData("not an email", ApiFixture.Password)]
    [InlineData("a@example.com", "short")]
    [InlineData("a@example.com", "")]
    public async Task Register_InvalidData_Returns400(string email, string password) =>
        Assert.Equal(HttpStatusCode.BadRequest, (await RegisterAsync(email, password)).StatusCode);

    [Fact]
    public async Task Login_IgnoresEmailCase()
    {
        await RegisterAsync(_email);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(_email.ToUpperInvariant(), ApiFixture.Password)).StatusCode);
    }

    [Fact]
    public async Task Login_WrongPasswordOrUnknownEmail_Returns401()
    {
        await RegisterAsync(_email);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(_email, "wrong password")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("x" + _email, ApiFixture.Password)).StatusCode);
    }

    [Theory]
    [InlineData("test")]
    [InlineData("not base64!")]
    public async Task Login_AccountWithoutRealHash_Returns401(string storedHash)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Users.Add(new User { Email = _email, Username = "old", PasswordHash = storedHash });
        await db.SaveChangesAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(_email, storedHash)).StatusCode);
    }

    [Theory]
    [InlineData("/api/users/me")]
    [InlineData("/api/categories")]
    [InlineData("/api/transaction")]
    public async Task WithoutToken_Returns401(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Client.GetAsync(url)).StatusCode);

    [Theory]
    [InlineData(ApiFixture.JwtKey, 60, HttpStatusCode.OK)]
    [InlineData(ApiFixture.JwtKey, -60, HttpStatusCode.Unauthorized)]
    [InlineData("a different signing key of 32+ bytes", 60, HttpStatusCode.Unauthorized)]
    public async Task Token_MustBeCorrectlySignedAndNotExpired(string key, int minutes, HttpStatusCode expected)
    {
        var registered = await (await RegisterAsync(_email)).Content.ReadFromJsonAsync<UserResponse>();
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "ExpenseTracker",
            Audience = "ExpenseTracker",
            Subject = new ClaimsIdentity([new Claim("sub", registered!.Id.ToString()), new Claim("ver", "0")]),
            IssuedAt = DateTime.UtcNow.AddHours(-2),
            NotBefore = DateTime.UtcNow.AddHours(-2),
            Expires = DateTime.UtcNow.AddMinutes(minutes),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256)
        });

        var response = await api.CreateClientWithToken(token).GetAsync("/api/users/me");

        Assert.Equal(expected, response.StatusCode);
    }

    private Task<HttpResponseMessage> RegisterAsync(string email, string password = ApiFixture.Password) =>
        api.Client.PostAsJsonAsync("/api/auth/register", new { email, username = "test", password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        api.Client.PostAsJsonAsync("/api/auth/login", new { email, password });
}
