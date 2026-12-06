using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using StackExchange.Redis;

namespace HelpDesk.Api.Infrastructure;

public static class RealtimeSetup
{
    public static WebApplicationBuilder AddHelpDeskRealtime(this WebApplicationBuilder builder)
    {
        var signalR = builder.Services.AddSignalR()
            .AddNewtonsoftJsonProtocol(o => JsonDefaults.Apply(o.PayloadSerializerSettings));   // camelCase, как в REST

        // Несколько экземпляров API (реплики за Gateway): события групп и пользователей доходят до клиентов
        // любого экземпляра через Redis. Без строки подключения "redis" работает один экземпляр, как раньше
        var redis = builder.Configuration.GetConnectionString("redis");
        if (!string.IsNullOrEmpty(redis))
        {
            signalR.AddStackExchangeRedis(redis, o => o.Configuration.ChannelPrefix = RedisChannel.Literal("helpdesk"));
            builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redis));
            builder.Services.AddHostedService<MembershipChangeListener>();
        }

        builder.Services.AddSingleton<ConnectionTracker>();
        builder.Services.AddSingleton<TicketNotifier>();
        builder.Services.AddSingleton<MembershipBroadcaster>();
        return builder;
    }

    public static WebApplication MapHelpDeskRealtime(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseStaticFiles();
        }

        app.MapHub<TicketHub>("/hubs/tickets", options =>
        {
            // Когда токен истекает, соединение закрывается; клиент переподключается уже со свежим токеном
            options.CloseOnAuthenticationExpiration = true;
        });
        return app;
    }
}