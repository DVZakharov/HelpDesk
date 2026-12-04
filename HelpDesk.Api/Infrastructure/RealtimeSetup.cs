using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;

namespace HelpDesk.Api.Infrastructure;

public static class RealtimeSetup
{
    public static WebApplicationBuilder AddHelpDeskRealtime(this WebApplicationBuilder builder)
    {
        builder.Services.AddSignalR()
            .AddNewtonsoftJsonProtocol(o => JsonDefaults.Apply(o.PayloadSerializerSettings));   // camelCase, как в REST
        builder.Services.AddSingleton<ConnectionTracker>();
        builder.Services.AddSingleton<TicketNotifier>();
        return builder;
    }

    public static WebApplication MapHelpDeskRealtime(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseStaticFiles();
        }

        app.MapHub<TicketHub>("/hubs/tickets");
        return app;
    }
}