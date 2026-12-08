namespace HelpDesk.Api.Infrastructure;

public static class CorsSetup
{
    private const string PolicyName = "web";

    public static WebApplicationBuilder AddHelpDeskCors(this WebApplicationBuilder builder)
    {
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                      ?? ["http://localhost:5173"];

        builder.Services.AddCors(o => o.AddPolicy(PolicyName, p => p
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));

        return builder;
    }

    public static WebApplication UseHelpDeskCors(this WebApplication app)
    {
        app.UseCors(PolicyName);
        return app;
    }
}