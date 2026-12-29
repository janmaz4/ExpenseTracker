using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Api.Tests;

// Blocking after failed logins, password reset and login with Google.
[Collection("Api")]
public class AccountRecoveryTests(ApiFixture api)
{
    private const string NewPassword = "a new password";
    private readonly string _email = $"{Guid.NewGuid():N}@example.com";

    [Fact]
    public async Task FiveFailedLogins_BlockAccountForLimitedTime()
    {
        await api.CreateUserAsync(_email);
        await FailLoginsAsync(5);

        Assert.Equal(HttpStatusCode.Locked, await LoginAsync(ApiFixture.Password));

        await UpdateUserAsync(s => s.SetProperty(u => u.LockedUntil, DateTime.UtcNow.AddSeconds(-1)));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(ApiFixture.Password));
    }

    [Fact]
    public async Task SuccessfulLogin_ClearsFailedAttempts()
    {
        await api.CreateUserAsync(_email);
        for (var i = 0; i < 2; i++)
        {
            await FailLoginsAsync(4);
            Assert.Equal(HttpStatusCode.OK, await LoginAsync(ApiFixture.Password));
        }
    }

    [Fact]
    public async Task SimultaneousLogins_CannotExceedLimit()
    {
        await api.CreateUserAsync(_email);
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => LoginAsync("wrong password")));
        Assert.Equal(5, results.Count(r => r == HttpStatusCode.Unauthorized));
        Assert.Equal(7, results.Count(r => r == HttpStatusCode.Locked));
    }

    [Fact]
    public async Task Reset_ChangesPasswordUnblocksAndLogsOut()
    {
        var user = await api.CreateUserAsync(_email);
        await FailLoginsAsync(5);
        var code = await RequestCodeAsync();

        Assert.Equal(HttpStatusCode.NoContent, await ResetAsync(code));

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(ApiFixture.Password));
        Assert.Equal(HttpStatusCode.OK, await LoginAsync(NewPassword));
        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(code));
    }

    [Fact]
    public async Task Reset_ExpiredCode_Returns400()
    {
        await api.CreateUserAsync(_email);
        var code = await RequestCodeAsync();
        await UpdateUserAsync(s => s.SetProperty(u => u.ResetCodeExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(code));
    }

    [Fact]
    public async Task Reset_CodeSentToPreviousEmail_Returns400()
    {
        var user = await api.CreateUserAsync(_email);
        var code = await RequestCodeAsync();
        await user.PutAsJsonAsync("/api/users/me", new { email = "new-" + _email, username = "test" });
        Assert.Equal(HttpStatusCode.BadRequest, await ResetAsync(code));
    }

    [Fact]
    public async Task ForgotPassword_UnknownEmail_LooksTheSameAndSendsNothing()
    {
        Assert.Equal(HttpStatusCode.NoContent, await ForgotAsync());
        Assert.Empty(SentToUser());
    }

    [Fact]
    public async Task ForgotPassword_RepeatedRequests_SendOneEmail()
    {
        await api.CreateUserAsync(_email);
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ForgotAsync()));
        Assert.Single(SentToUser());
    }

    [Fact]
    public async Task ForgotPassword_EmailFailure_Returns503AndAllowsRetry()
    {
        await api.CreateUserAsync(_email);
        api.Email.Fails = true;
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await ForgotAsync());
        }
        finally
        {
            api.Email.Fails = false;
        }
        await RequestCodeAsync();
    }

    [Fact]
    public async Task Google_CreatesAccountOnceWithoutPassword()
    {
        var first = await MeAsync(await GoogleAsync("g1"));
        // The Google account is recognized by its ID, even after its email changes.
        var second = await MeAsync(await GoogleAsync("g1", "changed-" + _email));

        Assert.Equal(_email, first.Email);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync("any password"));
    }

    [Fact]
    public async Task Google_ExistingUnconfirmedAccount_IsConnectedAndLosesPassword()
    {
        var registered = await api.CreateUserAsync(_email);
        var category = await ApiFixture.CreateCategoryAsync(registered);

        var user = await ReadClientAsync(await GoogleAsync("g1"));

        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync($"/api/categories/{category}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await registered.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(ApiFixture.Password));
    }

    [Fact]
    public async Task Google_ConfirmedAccount_KeepsPassword()
    {
        await api.CreateUserAsync(_email);
        await ResetAsync(await RequestCodeAsync());

        Assert.Equal(HttpStatusCode.OK, (await GoogleAsync("g1")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, await LoginAsync(NewPassword));
    }

    [Fact]
    public async Task Google_EmailConnectedToAnotherGoogleAccount_Returns409()
    {
        await GoogleAsync("g1");
        Assert.Equal(HttpStatusCode.Conflict, (await GoogleAsync("g2")).StatusCode);
    }

    [Fact]
    public async Task Reset_UnconfirmedEmail_DisconnectsGoogle()
    {
        // Someone with a Google account sets an email that is not theirs. Its owner then recovers the account.
        var other = await ReadClientAsync(await GoogleAsync("g1", "other-" + _email));
        await other.PutAsJsonAsync("/api/users/me", new { email = _email, username = "test" });
        var id = (await other.GetFromJsonAsync<UserResponse>("/api/users/me"))!.Id;

        await ResetAsync(await RequestCodeAsync());

        Assert.NotEqual(id, (await MeAsync(await GoogleAsync("g1", "other-" + _email))).Id);
    }

    [Fact]
    public async Task Google_InvalidToken_Returns401()
    {
        var response = await api.Client.PostAsJsonAsync("/api/auth/google", new { idToken = "invalid" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Google_NotConfigured_Returns503()
    {
        api.Google.IsConfigured = false;
        try
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await GoogleAsync("g1")).StatusCode);
        }
        finally
        {
            api.Google.IsConfigured = true;
        }
    }

    [Fact]
    public async Task RealGoogleValidator_RejectsForgedToken()
    {
        var config = new Microsoft.Extensions.Configuration.ConfigurationManager { ["Google:ClientId"] = "client" };
        Assert.Null(await new GoogleTokenValidator(config).ValidateAsync("not a token"));
    }

    private async Task FailLoginsAsync(int count)
    {
        for (var i = 0; i < count; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync("wrong password"));
        }
    }

    private async Task<HttpStatusCode> LoginAsync(string password) =>
        (await api.Client.PostAsJsonAsync("/api/auth/login", new { email = _email, password })).StatusCode;

    private async Task<HttpStatusCode> ForgotAsync() =>
        (await api.Client.PostAsJsonAsync("/api/auth/forgot-password", new { email = _email })).StatusCode;

    private async Task<HttpStatusCode> ResetAsync(string code) =>
        (await api.Client.PostAsJsonAsync("/api/auth/reset-password", new { code, newPassword = NewPassword })).StatusCode;

    private IEnumerable<string> SentToUser() => api.Email.Sent.Where(e => e.To == _email).Select(e => e.Body);

    private async Task<string> RequestCodeAsync()
    {
        Assert.Equal(HttpStatusCode.NoContent, await ForgotAsync());
        return Regex.Match(Assert.Single(SentToUser()), "[0-9A-F]{64}").Value;
    }

    // Account IDs are unique for each test because all tests share one database.
    private Task<HttpResponseMessage> GoogleAsync(string account, string? email = null)
    {
        var idToken = Guid.NewGuid().ToString();
        api.Google.Accounts[idToken] = new GoogleAccount($"{account}-{_email}", email ?? _email, "Jan");
        return api.Client.PostAsJsonAsync("/api/auth/google", new { idToken });
    }

    private async Task<HttpClient> ReadClientAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return api.CreateClientWithToken((await response.Content.ReadFromJsonAsync<LoginResponse>())!.Token);
    }

    private async Task<UserResponse> MeAsync(HttpResponseMessage response) =>
        (await (await ReadClientAsync(response)).GetFromJsonAsync<UserResponse>("/api/users/me"))!;

    private async Task UpdateUserAsync(Action<UpdateSettersBuilder<User>> update)
    {
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Users.Where(u => u.Email == _email).ExecuteUpdateAsync(update));
    }
}
