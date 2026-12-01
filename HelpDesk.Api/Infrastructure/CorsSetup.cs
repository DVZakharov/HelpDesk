namespace HelpDesk.Api.Infrastructure;

public static class CorsSetup
{
    private const string PolicyName = "web";

    public static WebApplicationBuilder AddHelpDeskCors(this WebApplicationBuilder builder)
    {
        // Адреса фронтенда можно переопределить в конфигурации: "Cors": { "Origins": [ ... ] }
        var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                      ?? ["http://localhost:5173"];   // порт Vite по умолчанию

        builder.Services.AddCors(o => o.AddPolicy(PolicyName, p => p
            .WithOrigins(origins)
            .AllowAnyHeader()        // в том числе X-Tenant-Id и служебные заголовки SignalR
            .AllowAnyMethod()
            .AllowCredentials()));   // SignalR делает запрос согласования с учётными данными

        return builder;
    }

    public static WebApplication UseHelpDeskCors(this WebApplication app)
    {
        app.UseCors(PolicyName);
        return app;
    }
}