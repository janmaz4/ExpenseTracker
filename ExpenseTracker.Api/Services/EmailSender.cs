using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace ExpenseTracker.Api.Services;

/// <summary>Sends emails.</summary>
public interface IEmailSender
{
    /// <summary>Sends a plain text email.</summary>
    Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default);
}

/// <summary>Sends emails through the SMTP server from the <c>Email</c> section of the configuration.</summary>
/// <remarks>In development, when no server is configured, emails are written to the console instead.</remarks>
public class SmtpEmailSender(IConfiguration config, IHostEnvironment environment, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    private readonly IConfigurationSection _settings = config.GetSection("Email");

    /// <inheritdoc />
    public async Task SendAsync(string to, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_settings["Host"]) && environment.IsDevelopment())
        {
            logger.LogWarning("Email:Host is not configured, so this email was not sent.\nTo: {To}\nSubject: {Subject}\n{Body}", to, subject, body);
            return;
        }

        using var message = CreateMessage(to, subject, body);
        using var client = await ConnectAsync(cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    private MimeMessage CreateMessage(string to, string subject, string body)
    {
        var message = new MimeMessage { Subject = subject, Body = new TextPart("plain") { Text = body } };
        message.From.Add(MailboxAddress.Parse(_settings["From"] ?? GetRequired("Username")));
        message.To.Add(MailboxAddress.Parse(to));
        return message;
    }

    private async Task<SmtpClient> ConnectAsync(CancellationToken cancellationToken)
    {
        // Port 587 requires encryption with STARTTLS, port 465 uses TLS from the start.
        var port = _settings.GetValue("Port", 587);
        var security = port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        var client = new SmtpClient { Timeout = 15_000 };
        try
        {
            await client.ConnectAsync(GetRequired("Host"), port, security, cancellationToken);
            await client.AuthenticateAsync(GetRequired("Username"), GetRequired("Password"), cancellationToken);
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private string GetRequired(string name) => _settings[name] is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"Email:{name} is not configured.");
}
