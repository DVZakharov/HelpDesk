using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using Marten;
using Wolverine;

namespace HelpDesk.Api.Features.Tickets;

// От имени этого «пользователя» система закрывает тикеты сама
public static class SystemActor
{
    public const string Id = "system";
    public const string Name = "Система";
}

// Срок, через который решённый тикет закрывается сам. Настройка: "HelpDesk": { "AutoCloseResolvedAfter": "7.00:00:00" }
public static class AutoCloseSettings
{
    public static TimeSpan From(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseResolvedAfter", TimeSpan.FromDays(7));
}

// Тикет перешёл в «Решён»; Id это Id тикета. Публикуется из ChangeTicketStatus через outbox
public record TicketResolved(Guid Id);

// Сработал срок. Если тикет решили заново, срок пересчитывается, поэтому сообщение несёт только интервал ожидания
public record AutoCloseTimeout(Guid Id, TimeSpan After) : TimeoutMessage(After);

// Сага «ожидание автозакрытия»: живёт, пока решённый тикет ждёт срока.
// Каждый раз, когда срок наступает, сага сверяется с самим тикетом, а не с историей сообщений:
// так порядок доставки сообщений (решён, снова открыт, решён) ни на что не влияет
public class TicketAutoClose : Saga
{
    public Guid Id { get; set; }

    public static (TicketAutoClose, AutoCloseTimeout) Start(TicketResolved message, IConfiguration config) =>
        (new TicketAutoClose { Id = message.Id }, new AutoCloseTimeout(message.Id, AutoCloseSettings.From(config)));

    // Сага уже ждёт: тикет решили повторно, а срок сверится с актуальным временем решения сам
    public void Handle(TicketResolved message)
    {
    }

    public async Task<AutoCloseTimeout?> Handle(
        AutoCloseTimeout timeout, IDocumentSession session, IMessageBus bus, IConfiguration config, CancellationToken ct)
    {
        var stream = await session.Events.FetchForWriting<Ticket>(Id, ct);
        var ticket = stream.Aggregate;

        // Тикет вернули в работу, закрыли вручную или удалили: ждать больше нечего
        if (ticket is null || ticket.Status != TicketStatus.Resolved)
        {
            MarkCompleted();
            return null;
        }

        // Решили заново позже, чем стартовала сага: ждём до нового срока
        var due = (ticket.ResolvedAt ?? DateTimeOffset.UtcNow) + AutoCloseSettings.From(config);
        var left = due - DateTimeOffset.UtcNow;
        if (left > TimeSpan.Zero)
        {
            return new AutoCloseTimeout(Id, left);
        }

        stream.AppendOne(new TicketStatusChanged(TicketStatus.Closed, SystemActor.Id));

        var tenantId = Guid.Parse(session.TenantId);
        var notes = await NotificationRecipients.FilterAsync(
            session, tenantId, NotificationRules.ForStatus(ticket, TicketStatus.Closed, SystemActor.Id), ct);
        session.StoreObjects(notes);

        await bus.PublishAsync(new TicketChanged(tenantId, Id));
        await bus.PublishNotificationsAsync(tenantId, notes);

        MarkCompleted();
        return null;
    }
}
