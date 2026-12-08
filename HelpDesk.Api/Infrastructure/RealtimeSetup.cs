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
            options.CloseOnAuthenticationExpiration = true;
        });
        return app;
    }
}