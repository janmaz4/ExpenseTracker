using System.Security.Claims;
using ExpenseTracker.Api.Models;
using Microsoft.IdentityModel.JsonWebTokens;

namespace ExpenseTracker.Api.Auth;

/// <summary>Reads data from the token of the logged-in user.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>Name of the claim with <see cref="User.TokenVersion"/>.</summary>
    public const string TokenVersionClaim = "ver";

    /// <summary>Returns the ID of the logged-in user.</summary>
    public static int GetUserId(this ClaimsPrincipal user) => int.Parse(user.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    /// <summary>Returns the token version, or <c>null</c> when the token does not have one.</summary>
    public static int? GetTokenVersion(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(TokenVersionClaim), out var version) ? version : null;
}
