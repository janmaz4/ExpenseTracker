using System.Security.Cryptography;
using System.Text;
using ExpenseTracker.Api.Models;
using ExpenseTracker.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Auth;

/// <summary>Lets users set a new password with a code sent by email.</summary>
public class PasswordResetService(AppDbContext context, IPasswordHasher<User> hasher, IEmailSender emailSender,
    ILogger<PasswordResetService> logger)
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan EmailInterval = TimeSpan.FromMinutes(1);

    /// <summary>Emails a code if the account exists and no code was sent in the last minute.</summary>
    /// <returns><c>false</c> when the email could not be sent.</returns>
    public async Task<bool> SendCodeAsync(string email, CancellationToken cancellationToken)
    {
        email = User.NormalizeEmail(email);
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var codeHash = HashCode(code);
        if (!await TrySaveCodeAsync(email, codeHash, cancellationToken))
        {
            return true;
        }

        try
        {
            await emailSender.SendAsync(email, "ExpenseTracker: reset hasła",
                $"Kod do ustawienia nowego hasła:\n\n{code}\n\nKod działa przez 30 minut. Jeśli to nie Ty, zignoruj tę wiadomość.",
                cancellationToken);
            return true;
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(e, "Could not send a password reset email.");
            // Lets the user try again right away.
            await context.Users.Where(u => u.ResetCodeHash == codeHash).ExecuteUpdateAsync(s => s
                .SetProperty(u => u.ResetCodeHash, (string?)null)
                .SetProperty(u => u.ResetCodeExpiresAt, (DateTime?)null), CancellationToken.None);
            return false;
        }
    }

    /// <summary>Sets a new password, unblocks the account and logs it out everywhere.</summary>
    /// <returns><c>false</c> when the code is wrong, used or expired.</returns>
    public async Task<bool> ResetAsync(string code, string newPassword)
    {
        var codeHash = HashCode(code.Trim());
        var now = DateTime.UtcNow;
        var passwordHash = hasher.HashPassword(new User(), newPassword);

        // One statement, so that a code cannot be used twice at the same time.
        return await context.Users.Where(u => u.ResetCodeHash == codeHash && u.ResetCodeExpiresAt > now)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.PasswordHash, passwordHash)
                .SetProperty(u => u.ResetCodeHash, (string?)null)
                .SetProperty(u => u.ResetCodeExpiresAt, (DateTime?)null)
                .SetProperty(u => u.FailedLogins, 0)
                .SetProperty(u => u.LockedUntil, (DateTime?)null)
                .SetProperty(u => u.TokenVersion, u => u.TokenVersion + 1)
                // The Google account may belong to someone who set this email without owning it.
                .SetProperty(u => u.GoogleId, u => u.EmailConfirmed ? u.GoogleId : null)
                .SetProperty(u => u.EmailConfirmed, true)) > 0;
    }

    // One statement, so that simultaneous requests send only one email.
    private async Task<bool> TrySaveCodeAsync(string email, string codeHash, CancellationToken cancellationToken)
    {
        var expiresAt = DateTime.UtcNow + CodeLifetime;
        return await context.Users
            .Where(u => u.Email == email && (u.ResetCodeExpiresAt == null || u.ResetCodeExpiresAt <= expiresAt - EmailInterval))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.ResetCodeHash, codeHash)
                .SetProperty(u => u.ResetCodeExpiresAt, expiresAt), cancellationToken) > 0;
    }

    // The code is long and random, so a fast hash is enough. Codes read from a stolen database are useless.
    private static string HashCode(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
}
