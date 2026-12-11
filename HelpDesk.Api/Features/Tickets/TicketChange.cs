using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using JasperFx;
using Marten;
using Wolverine;

namespace HelpDesk.Api.Features.Tickets;

public static class TicketChangeExtensions
{
    public const string ConcurrencyMessage = "Тикет только что изменили. Обновите страницу и повторите действие";

    public static async Task StageNotificationsAsync(
        this IDocumentSession session, IMessageBus bus, Guid tenantId, List<Notification> notes,
        CancellationToken ct, bool filter = true)
    {
        if (notes.Count == 0) return;

        if (filter)
        {
            notes = await NotificationRecipients.FilterAsync(session, tenantId, notes, ct);
        }

        session.StoreObjects(notes);
        await bus.PublishNotificationsAsync(tenantId, notes);
    }

    public static async Task<Result<TicketResponse>> SaveTicketChangeAsync(
        this IDocumentSession session, IMessageBus bus, Guid tenantId, Guid ticketId,
        List<Notification> notes, CancellationToken ct)
    {
        await bus.PublishAsync(new TicketChanged(tenantId, ticketId));
        await session.StageNotificationsAsync(bus, tenantId, notes, ct);

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result<TicketResponse>.Conflict(ConcurrencyMessage);
        }

        var updated = (await session.LoadAsync<Ticket>(ticketId, ct))!;
        var policy = await session.LoadSlaPolicyAsync(tenantId, ct);

        return Result<TicketResponse>.Ok(TicketResponse.From(updated, policy));
    }
}
