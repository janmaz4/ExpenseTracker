using Google.Apis.Auth;

namespace ExpenseTracker.Api.Auth;

/// <summary>A Google account confirmed by Google.</summary>
/// <param name="Id">Permanent account ID. Unlike the email, it never changes.</param>
/// <param name="Email">Email address, verified by Google.</param>
/// <param name="Name">Display name, if known.</param>
public record GoogleAccount(string Id, string Email, string? Name);

/// <summary>Checks ID tokens issued by Google.</summary>
public interface IGoogleTokenValidator
{
    /// <summary>Whether login with Google is set up.</summary>
    bool IsConfigured { get; }

    /// <summary>Returns the account, or <c>null</c> when the token is invalid or the email is not verified.</summary>
    Task<GoogleAccount?> ValidateAsync(string idToken);
}

/// <summary>Accepts only tokens issued for the application from <c>Google:ClientId</c>.</summary>
public class GoogleTokenValidator(IConfiguration config) : IGoogleTokenValidator
{
    private readonly string? _clientId = config["Google:ClientId"];

    /// <inheritdoc />
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_clientId);

    /// <inheritdoc />
    public async Task<GoogleAccount?> ValidateAsync(string idToken)
    {
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [_clientId!] });
            return payload.EmailVerified ? new GoogleAccount(payload.Subject, payload.Email, payload.Name) : null;
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
