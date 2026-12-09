namespace HelpDesk.Api.Features.Tickets;

public static class AutoCloseSettings
{
    public static TimeSpan From(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseResolvedAfter", TimeSpan.FromDays(7));
}
