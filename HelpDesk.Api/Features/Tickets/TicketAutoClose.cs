using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using Marten;
using Wolverine;

namespace HelpDesk.Api.Features.Tickets;

public static class SystemActor
{
    public const string Id = "system";
    public const string Name = "Система";
}

public static class AutoCloseSettings
{
    public static TimeSpan From(IConfiguration config) =>
        config.GetValue("HelpDesk:AutoCloseResolvedAfter", TimeSpan.FromDays(7));
}

public record TicketResolved(Guid Id);

public record AutoCloseTimeout(Guid Id, TimeSpan After) : TimeoutMessage(After);

public class TicketAutoClose : Saga
{
    public Guid Id { get; set; }

    public static (TicketAutoClose, AutoCloseTimeout) Start(TicketResolved message, IConfiguration config) =>
        (new TicketAutoClose { Id = message.Id }, new AutoCloseTimeout(message.Id, AutoCloseSettings.From(config)));

    public void Handle(TicketResolved message)
    {
    }

    public async Task<AutoCloseTimeout?> Handle(
        AutoCloseTimeout timeout, IDocumentSession session, IMessageBus bus, IConfiguration config, CancellationToken ct)
    {
        var stream = await session.Events.FetchForWriting<Ticket>(Id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null || ticket.Status != TicketStatus.Resolved)
        {
            MarkCompleted();
            return null;
        }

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
