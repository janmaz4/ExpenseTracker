using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ExpenseTracker.Api.Tests;

// Runs the API against a temporary PostgreSQL server that is removed after the tests.
// Requires initdb and pg_ctl on PATH (the bin directory of the PostgreSQL installation).
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "expensetracker-tests-" + Guid.NewGuid().ToString("N"));
    private readonly int _port = GetFreePort();
    private bool _started;

    public HttpClient Client { get; private set; } = null!;
    public FakeAi Ai { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not the Development environment, so user secrets pointing to the real database are not loaded.
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                $"Host=127.0.0.1;Port={_port};Database=expensetracker_test;Username=postgres",
            ["Ai:BaseUrl"] = "http://ai.test",
            ["Ai:Token"] = "test-token"
        }));
        // Tests never call the real AI service.
        builder.ConfigureServices(services =>
            services.AddHttpClient<TransactionClassifier>().ConfigurePrimaryHttpMessageHandler(() => Ai));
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

    public async Task<int> CreateUserAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/users",
            new { email = "test@example.com", username = "test", passwordHash = "sekret" });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<UserResponse>())!.Id;
    }

    public async Task<int> CreateCategoryAsync(int userId, string name = "Food")
    {
        var response = await Client.PostAsJsonAsync("/api/categories", new { userId, name });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CategoryResponse>())!.Id;
    }

    public async Task<int> CreateTransactionAsync(int userId, int categoryId)
    {
        var response = await Client.PostAsJsonAsync("/api/transaction/manual",
            new { userId, categoryId, amount = 1, date = "2026-12-22" });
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
