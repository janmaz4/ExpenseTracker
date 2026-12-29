using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Auth;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Api.Tests;

// Runs the API against a temporary PostgreSQL server that is removed after the tests.
// Requires initdb and pg_ctl on PATH (the bin directory of the PostgreSQL installation).
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "correct password";
    public const string JwtKey = "test signing key with at least 32 bytes";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "expensetracker-tests-" + Guid.NewGuid().ToString("N"));
    private readonly int _port = GetFreePort();
    private bool _started;

    // Not logged in.
    public HttpClient Client { get; private set; } = null!;
    public FakeAi Ai { get; } = new();
    public FakeEmail Email { get; } = new();
    public FakeGoogle Google { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not the Development environment, so user secrets pointing to the real database are not loaded.
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                $"Host=127.0.0.1;Port={_port};Database=expensetracker_test;Username=postgres",
            ["Ai:BaseUrl"] = "http://ai.test",
            ["Ai:Token"] = "test-token",
            ["Jwt:Key"] = JwtKey
        }));
        // Tests never call the real AI service, Google or an email server.
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient<TransactionClassifier>().ConfigurePrimaryHttpMessageHandler(() => Ai);
            services.AddSingleton<IEmailSender>(Email);
            services.AddSingleton<IGoogleTokenValidator>(Google);
        });
    }

    public async Task InitializeAsync()
    {
        Run("initdb", "-D", _dir, "-U", "postgres", "-A", "trust", "-E", "UTF8", "--locale=C", "-N");
        Run("pg_ctl", "-D", _dir, "-s", "-w", "-l", Path.Combine(_dir, "server.log"),
            "-o", $"-p {_port} -c listen_addresses=127.0.0.1 -c fsync=off", "start");
        _started = true;

        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        Client = CreateClient();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        if (_started)
        {
            Run("pg_ctl", "-D", _dir, "-s", "-w", "-m", "immediate", "stop");
        }
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    // Registers a new user and returns a client that is logged in as them.
    public async Task<HttpClient> CreateUserAsync(string? email = null)
    {
        email ??= $"{Guid.NewGuid():N}@example.com";
        var registered = await Client.PostAsJsonAsync("/api/auth/register", new { email, username = "test", password = Password });
        registered.EnsureSuccessStatusCode();
        var response = await Client.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        response.EnsureSuccessStatusCode();
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return CreateClientWithToken(login!.Token);
    }

    public HttpClient CreateClientWithToken(string token)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static async Task<int> CreateCategoryAsync(HttpClient user, string name = "Food")
    {
        var response = await user.PostAsJsonAsync("/api/categories", new { name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryResponse>())!.Id;
    }

    public static async Task<int> CreateTransactionAsync(HttpClient user, int categoryId)
    {
        var response = await user.PostAsJsonAsync("/api/transaction/manual",
            new { categoryId, amount = 1, date = "2026-12-22" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TransactionResponse>())!.Id;
    }

    private static void Run(string program, params string[] args)
    {
        // Output is not redirected: the server inherits it from pg_ctl, so reading it would never finish.
        using var process = Process.Start(new ProcessStartInfo(program, args) { UseShellExecute = false })!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{program} exited with code {process.ExitCode}.");
        }
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFixture>;
