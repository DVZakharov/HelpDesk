namespace HelpDesk.Api.Infrastructure;

public static class ObservabilitySetup
{
    public static WebApplicationBuilder AddHelpDeskTelemetry(this WebApplicationBuilder builder)
    {
        builder.Services.AddOpenTelemetry()
            .WithTracing(t => t.AddSource("Wolverine").AddSource("Marten"))
            .WithMetrics(m => m.AddMeter("Wolverine").AddMeter("Marten"));

        return builder;
    }
}