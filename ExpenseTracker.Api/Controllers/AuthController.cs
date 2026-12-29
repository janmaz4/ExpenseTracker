using ExpenseTracker.Api.Auth;
using ExpenseTracker.Api.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.Api.Controllers;

/// <summary>Registers and logs in users and recovers passwords. The only endpoints that work without a token.</summary>
[ApiController]
[AllowAnonymous]
[Route("api/[controller]")]
public class AuthController(AccountService accounts, PasswordResetService passwordReset, IGoogleTokenValidator google) : ControllerBase
{
    /// <summary>Creates an account.</summary>
    /// <param name="request">Data for a new account.</param>
    /// <response code="200">The created user. Log in to get a token.</response>
    /// <response code="400">The data is invalid.</response>
    /// <response code="409">The email is already taken.</response>
    [HttpPost("register")]
    [ProducesResponseType<UserResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var user = await accounts.RegisterAsync(request);
        return user == null
            ? Problem(statusCode: StatusCodes.Status409Conflict, detail: "The email is already taken.")
            : Ok(UserResponse.From(user));
    }

    /// <summary>Logs in with a password and returns a token.</summary>
    /// <remarks>
    /// Send the token with other requests in the header <c>Authorization: Bearer TOKEN</c>.
    /// After 5 failed attempts in a row, logging in with a password is blocked for 15 minutes. Resetting the password unblocks it.
    /// </remarks>
    /// <param name="request">Login data.</param>
    /// <response code="200">The token.</response>
    /// <response code="401">The email or password is wrong.</response>
    /// <response code="423">Too many failed attempts. Try again later or reset the password.</response>
    [HttpPost("login")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login([FromBody] LoginRequest request) =>
        ToResponse(await accounts.LoginAsync(request), "The email or password is wrong.");

    /// <summary>Logs in with Google and returns a token. Creates an account on the first login.</summary>
    /// <remarks>An existing account with the same email is connected to the Google account.</remarks>
    /// <param name="request">The ID token received from Google.</param>
    /// <response code="200">The token, the same as after logging in with a password.</response>
    /// <response code="401">The Google token is invalid.</response>
    /// <response code="409">The email belongs to an account connected to a different Google account.</response>
    /// <response code="503">Login with Google is not configured.</response>
    [HttpPost("google")]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> LoginWithGoogle([FromBody] GoogleLoginRequest request) => google.IsConfigured
        ? ToResponse(await accounts.LoginWithGoogleAsync(request.IdToken), "The Google token is invalid.")
        : Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "Login with Google is not configured.");

    /// <summary>Emails a code for setting a new password.</summary>
    /// <remarks>The code works once, for 30 minutes. A new one can be requested after a minute.</remarks>
    /// <param name="request">Email address of the account.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <response code="204">The code was sent if the account exists.</response>
    /// <response code="503">The email could not be sent.</response>
    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken) =>
        await passwordReset.SendCodeAsync(request.Email, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status503ServiceUnavailable, detail: "The email could not be sent. Try again later.");

    /// <summary>Sets a new password using the emailed code.</summary>
    /// <remarks>Also unblocks the account and logs it out everywhere.</remarks>
    /// <param name="request">The code and a new password.</param>
    /// <response code="204">The password was changed. Log in with the new one.</response>
    /// <response code="400">The code is wrong, used or expired, or the password is invalid.</response>
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        if (!await passwordReset.ResetAsync(request.Code, request.NewPassword))
        {
            ModelState.AddModelError(nameof(request.Code), "The code is wrong, used or expired.");
            return ValidationProblem(ModelState);
        }
        return NoContent();
    }

    private ObjectResult ToResponse(LoginResult result, string invalidCredentials) => result.Status switch
    {
        LoginStatus.Success => Ok(result.Login),
        LoginStatus.InvalidCredentials => Problem(statusCode: StatusCodes.Status401Unauthorized, detail: invalidCredentials),
        LoginStatus.Locked => Problem(statusCode: StatusCodes.Status423Locked,
            detail: "Too many failed login attempts. Try again in 15 minutes or reset the password."),
        LoginStatus.EmailTaken => Problem(statusCode: StatusCodes.Status409Conflict,
            detail: "The email belongs to an account connected to a different Google account."),
        _ => throw new InvalidOperationException($"Unknown login status: {result.Status}.")
    };
}
