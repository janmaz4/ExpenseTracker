using ExpenseTracker.Api;
using ExpenseTracker.Api.Auth;
using ExpenseTracker.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddApiDescription();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddAuth();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddHttpClient<TransactionClassifier>(client => client.Timeout = TimeSpan.FromSeconds(30));

var app = builder.Build();

// Fail at startup, not at the first login, when the signing key is not configured.
app.Services.GetRequiredService<TokenService>();

if (app.Environment.IsDevelopment())
{
    app.UseSwaggerPage();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();

// Every endpoint requires a token unless it is marked with [AllowAnonymous].
app.MapControllers().RequireAuthorization();
app.Run();
