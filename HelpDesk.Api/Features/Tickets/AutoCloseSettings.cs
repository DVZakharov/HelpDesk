namespace HelpDesk.Api.Features.Tickets;

public static class AutoCloseSettings
{
    // Через сколько после «Решён» тикет закрывается сам (HelpDesk:AutoCloseResolvedAfter, по умолчанию 7 дней)
    public static TimeSpan From(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseResolvedAfter", TimeSpan.FromDays(7));
}
