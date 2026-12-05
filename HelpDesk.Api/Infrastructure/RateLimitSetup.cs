using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Infrastructure;

public static class RateLimitPolicies
{
    // Строгий лимит для действий, которые создают данные: организации, тикеты, ссылки на загрузку
    public const string Create = "create";
}

public static class RateLimitSetup
{
    public static WebApplicationBuilder AddHelpDeskRateLimiting(this WebApplicationBuilder builder)
    {
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Общий лимит на пользователя (для анонимных запросов на IP). SignalR и проверки здоровья не считаем
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                var path = http.Request.Path;
                if (path.StartsWithSegments("/hubs") || path.StartsWithSegments("/health") || path.StartsWithSegments("/alive"))
                    return RateLimitPartition.GetNoLimiter("exempt");

                return RateLimitPartition.GetFixedWindowLimiter(PartitionKey(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 300,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                });
            });

            options.AddPolicy(RateLimitPolicies.Create, http =>
                RateLimitPartition.GetFixedWindowLimiter(PartitionKey(http), _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
        });

        return builder;
    }

    private static string PartitionKey(HttpContext http) =>
        http.User.FindFirst("sub")?.Value is { } sub
            ? $"user:{sub}"
            : $"ip:{http.Connection.RemoteIpAddress}";
}
