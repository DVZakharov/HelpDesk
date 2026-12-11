using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using Marten;
using Wolverine;

namespace HelpDesk.Api.Features.Tickets;

public record TicketAwaitingClient(Guid Id);

public record WaitingExpiryTimeout(Guid Id, TimeSpan After) : TimeoutMessage(After);

/// <summary>
/// Закрывает тикет, если клиент так и не ответил. Как и автозакрытие решённых тикетов, при срабатывании
/// заново сверяется с тикетом: клиент мог ответить, а сотрудник — снова поставить ожидание.
/// </summary>
public class TicketWaitingExpiry : Saga
{
    public Guid Id { get; set; }

    public static (TicketWaitingExpiry, WaitingExpiryTimeout) Start(TicketAwaitingClient message, IConfiguration config) =>
        (new TicketWaitingExpiry { Id = message.Id }, new WaitingExpiryTimeout(message.Id, AutoCloseSettings.Waiting(config)));

    public void Handle(TicketAwaitingClient message)
    {
    }

    public async Task<WaitingExpiryTimeout?> Handle(
        WaitingExpiryTimeout timeout, IDocumentSession session, IMessageBus bus, IConfiguration config, CancellationToken ct)
    {
        var stream = await session.Events.FetchForWriting<Ticket>(Id, ct);
        var ticket = stream.Aggregate;

        if (ticket?.WaitingSince is not { } since)
        {
            MarkCompleted();
            return null;
        }

        var left = since + AutoCloseSettings.Waiting(config) - DateTimeOffset.UtcNow;
        if (left > TimeSpan.Zero)
        {
            return new WaitingExpiryTimeout(Id, left);
        }

        stream.AppendOne(new TicketStatusChanged(TicketStatus.Closed, SystemActor.Id));

        var tenantId = Guid.Parse(session.TenantId);
        await bus.PublishAsync(new TicketChanged(tenantId, Id));
        await session.StageNotificationsAsync(
            bus, tenantId, NotificationRules.ForStatus(ticket, TicketStatus.Closed, SystemActor.Id), ct);

        MarkCompleted();
        return null;
    }
}
