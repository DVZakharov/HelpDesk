namespace HelpDesk.Api.Features.Tickets;

public static class AutoCloseSettings
{
    public static TimeSpan From(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseResolvedAfter", TimeSpan.FromDays(7));

    /// <summary>Сколько тикет может ждать ответа клиента, прежде чем закроется сам.</summary>
    public static TimeSpan Waiting(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseWaitingAfter", TimeSpan.FromDays(7));
}
