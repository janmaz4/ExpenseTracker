using System.Collections.Concurrent;
using ExpenseTracker.Api.Auth;
using ExpenseTracker.Api.Services;

namespace ExpenseTracker.Api.Tests;

// Records emails instead of sending them.
public class FakeEmail : IEmailSender
{
    public ConcurrentQueue<(string To, string Body)> Sent { get; } = new();
    public bool Fails { get; set; }

    public Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (Fails)
        {
            throw new InvalidOperationException("The email server does not respond.");
        }
        Sent.Enqueue((to, body));
        return Task.CompletedTask;
    }
}

// Accepts only the tokens added by tests.
public class FakeGoogle : IGoogleTokenValidator
{
    public ConcurrentDictionary<string, GoogleAccount> Accounts { get; } = new();
    public bool IsConfigured { get; set; } = true;

    public Task<GoogleAccount?> ValidateAsync(string idToken) => Task.FromResult(Accounts.GetValueOrDefault(idToken));
}
