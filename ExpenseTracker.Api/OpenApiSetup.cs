using Microsoft.OpenApi;

namespace ExpenseTracker.Api;

/// <summary>Configures the API description and Swagger UI.</summary>
public static class OpenApiSetup
{
    /// <summary>Adds the API description, including the Authorize button for the login token.</summary>
    public static void AddApiDescription(this IServiceCollection services) =>
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" }
            };
            document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
            return Task.CompletedTask;
        }));

    /// <summary>Serves Swagger UI at <c>/swagger</c> and redirects the main page to it.</summary>
    public static void UseSwaggerPage(this WebApplication app)
    {
        app.MapOpenApi();
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint("/openapi/v1.json", "ExpenseTracker API");
            options.EnablePersistAuthorization();
        });
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
    }
}
