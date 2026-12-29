using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ExpenseTracker.Api.Dtos;
using ExpenseTracker.Api.Models;

namespace ExpenseTracker.Api.Auth;

/// <summary>Issues login tokens (JWT) and defines how they are validated.</summary>
public class TokenService
{
    private const string Issuer = "ExpenseTracker";
    private const int MinKeyBytes = 32;
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);
    private readonly SymmetricSecurityKey _key;

    /// <summary>Reads the signing key from <c>Jwt:Key</c>.</summary>
    /// <exception cref="InvalidOperationException">The key is missing or too short.</exception>
    public TokenService(IConfiguration config)
    {
        var key = Encoding.UTF8.GetBytes(config["Jwt:Key"] ?? "");
        if (key.Length < MinKeyBytes)
        {
            throw new InvalidOperationException(
                $"Jwt:Key must have at least {MinKeyBytes} bytes. Set it with: dotnet user-secrets set \"Jwt:Key\" \"<random text>\"");
        }
        _key = new SymmetricSecurityKey(key);
    }

    /// <summary>Rules that a token has to meet.</summary>
    public TokenValidationParameters ValidationParameters => new()
    {
        ValidIssuer = Issuer,
        ValidAudience = Issuer,
        IssuerSigningKey = _key,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
    };

    /// <summary>Creates a token for the user.</summary>
    public LoginResponse Create(User user)
    {
        var expiresAt = DateTime.UtcNow.Add(Lifetime);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Issuer,
            Subject = new ClaimsIdentity([
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimsPrincipalExtensions.TokenVersionClaim, user.TokenVersion.ToString())]),
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(_key, SecurityAlgorithms.HmacSha256)
        });
        return new LoginResponse(token, expiresAt);
    }
}
