using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Auth;

/// <summary>Outcome of a login attempt.</summary>
public enum LoginStatus
{
    /// <summary>The user is logged in.</summary>
    Success,
    /// <summary>The password, email or Google token is wrong.</summary>
    InvalidCredentials,
    /// <summary>Too many failed attempts.</summary>
    Locked,
    /// <summary>The email belongs to an account that cannot be connected to this Google account.</summary>
    EmailTaken
}

/// <summary>Result of a login attempt.</summary>
/// <param name="Status">Outcome.</param>
/// <param name="Login">The token, only after a successful login.</param>
public record LoginResult(LoginStatus Status, LoginResponse? Login = null);

/// <summary>Creates accounts and logs users in with a password or Google.</summary>
public class AccountService(AppDbContext context, IPasswordHasher<User> hasher, TokenService tokens, IGoogleTokenValidator google)
{
    private const int MaxFailedLogins = 5;
    private static readonly TimeSpan LockTime = TimeSpan.FromMinutes(15);

    // Verified when there is no password to check, so that response time does not reveal it.
    private static readonly string DummyHash = new PasswordHasher<User>().HashPassword(new User(), "dummy");

    /// <summary>Creates an account with a password.</summary>
    /// <returns>The user, or <c>null</c> when the email is taken.</returns>
    public async Task<User?> RegisterAsync(RegisterRequest request)
    {
        var user = new User { Email = User.NormalizeEmail(request.Email), Username = request.Username };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        context.Users.Add(user);
        return await context.TrySaveUserAsync(user) ? user : null;
    }

    /// <summary>Logs in with a password. Blocks the account for some time after too many failed attempts.</summary>
    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        var email = User.NormalizeEmail(request.Email);
        var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Email == email);
        if (user != null && !await TryCountAttemptAsync(user.Id))
        {
            return new LoginResult(LoginStatus.Locked);
        }
        if (!IsPasswordCorrect(user, request.Password))
        {
            return new LoginResult(LoginStatus.InvalidCredentials);
        }
        await context.Users.Where(u => u.Id == user!.Id).ExecuteUpdateAsync(s => s
            .SetProperty(u => u.FailedLogins, 0)
            .SetProperty(u => u.LockedUntil, (DateTime?)null));
        return Success(user!);
    }

    /// <summary>Logs in with a Google ID token. Creates an account or connects an existing one if needed.</summary>
    public async Task<LoginResult> LoginWithGoogleAsync(string idToken)
    {
        var account = await google.ValidateAsync(idToken);
        if (account == null)
        {
            return new LoginResult(LoginStatus.InvalidCredentials);
        }
        var user = await context.Users.FirstOrDefaultAsync(u => u.GoogleId == account.Id) ?? await ConnectGoogleAsync(account);
        return user == null ? new LoginResult(LoginStatus.EmailTaken) : Success(user);
    }

    private LoginResult Success(User user) => new(LoginStatus.Success, tokens.Create(user));

    // Returns null when the email belongs to an account connected to a different Google account.
    private async Task<User?> ConnectGoogleAsync(GoogleAccount account)
    {
        var email = User.NormalizeEmail(account.Email);
        var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email);
        if (user == null)
        {
            user = new User { Email = email, Username = account.Name ?? email };
            context.Users.Add(user);
        }
        else if (user.GoogleId != null)
        {
            return null;
        }
        else if (!user.EmailConfirmed)
        {
            // Anyone could have registered with this email. Its real owner must not share the account with them.
            user.PasswordHash = "";
            user.TokenVersion++;
        }
        user.GoogleId = account.Id;
        user.EmailConfirmed = true;
        return await context.TrySaveUserAsync(user) ? user : null;
    }

    // Counts the attempt before the password is checked, in one statement, so that simultaneous attempts cannot exceed the limit.
    // A successful login clears the count. Returns false when the account is blocked.
    private async Task<bool> TryCountAttemptAsync(int userId)
    {
        var now = DateTime.UtcNow;
        DateTime? lockedUntil = now + LockTime;
        return await context.Users.Where(u => u.Id == userId && (u.LockedUntil == null || u.LockedUntil <= now))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.LockedUntil, u => u.FailedLogins + 1 >= MaxFailedLogins ? lockedUntil : null)
                .SetProperty(u => u.FailedLogins, u => u.FailedLogins + 1 >= MaxFailedLogins ? 0 : u.FailedLogins + 1)) > 0;
    }

    private bool IsPasswordCorrect(User? user, string password)
    {
        // The hash is empty when the account was created with Google.
        var hash = string.IsNullOrEmpty(user?.PasswordHash) ? null : user.PasswordHash;
        try
        {
            var result = hasher.VerifyHashedPassword(user ?? new User(), hash ?? DummyHash, password);
            return hash != null && result != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            // Accounts created before registration existed may hold any text instead of a hash.
            return false;
        }
    }
}
