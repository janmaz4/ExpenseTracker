using ExpenseTracker.Api.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Api.Auth;

/// <summary>Registers everything needed for accounts and logging in.</summary>
public static class AuthSetup
{
    /// <summary>Adds accounts, password reset, login with Google and token validation.</summary>
    public static void AddAuth(this IServiceCollection services)
    {
        services.AddSingleton<TokenService>();
        services.AddSingleton<IGoogleTokenValidator, GoogleTokenValidator>();
        services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<AccountService>();
        services.AddScoped<PasswordResetService>();

        services.AddAuthorization();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<TokenService>((options, tokens) =>
        {
            options.MapInboundClaims = false;
            options.TokenValidationParameters = tokens.ValidationParameters;
            options.Events = new JwtBearerEvents { OnTokenValidated = RejectRevokedTokenAsync };
        });
    }

    // A token must stop working as soon as its user is deleted or resets the password.
    private static async Task RejectRevokedTokenAsync(TokenValidatedContext context)
    {
        var userId = context.Principal!.GetUserId();
        var version = context.Principal!.GetTokenVersion();
        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
        if (!await db.Users.AnyAsync(u => u.Id == userId && u.TokenVersion == version, context.HttpContext.RequestAborted))
        {
            context.Fail("The token is no longer valid.");
        }
    }
}
