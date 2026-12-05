using HelpDesk.Api.Features.Attachments;
using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tickets;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

// Все отправки идут после коммита в базу. Сбой SignalR не должен превращать уже сохранённое действие в ошибку,
// поэтому он только пишется в лог, а клиент перечитывает данные при переподключении
public class TicketNotifier(IHubContext<TicketHub> hub, ConnectionTracker tracker, ILogger<TicketNotifier> log)
{
    private async Task SafeAsync(string what, Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "Не удалось отправить событие SignalR: {Event}", what);
        }
    }

    public Task CommentAddedAsync(Guid tenantId, TicketComment comment, CancellationToken ct)
    {
        var group = comment.Internal
            ? TicketHub.StaffGroup(tenantId, comment.TicketId)
            : TicketHub.PublicGroup(tenantId, comment.TicketId);
        return SafeAsync("commentAdded", () => hub.Clients.Group(group).SendAsync("commentAdded", comment, ct));
    }

    public Task TicketUpdatedAsync(Guid tenantId, Ticket ticket, CancellationToken ct) =>
        SafeAsync("ticketUpdated", () =>
            hub.Clients.Group(TicketHub.PublicGroup(tenantId, ticket.Id)).SendAsync("ticketUpdated", ticket, ct));

    public Task AttachmentAddedAsync(Guid tenantId, Attachment attachment, CancellationToken ct) =>
        SafeAsync("attachmentAdded", () =>
            hub.Clients.Group(TicketHub.PublicGroup(tenantId, attachment.TicketId)).SendAsync("attachmentAdded", attachment, ct));

    public Task NotificationsCreatedAsync(Guid tenantId, IEnumerable<Notification> items, CancellationToken ct) =>
        SafeAsync("notification", () => Task.WhenAll(items.Select(n =>
            hub.Clients.Group(TicketHub.InboxGroup(tenantId, n.UserId)).SendAsync("notification", n, ct))));

    public Task MembershipChangedAsync(Guid tenantId, string userId, bool removed, CancellationToken ct) =>
        SafeAsync("membershipChanged", async () =>
        {
            if (removed)
            {
                // Сначала сообщаем, потом отключаем личный канал
                await hub.Clients.Group(TicketHub.InboxGroup(tenantId, userId))
                    .SendAsync("membershipRemoved", new { tenantId }, ct);
            }

            var taken = tracker.Take(userId, tenantId, includeInbox: removed);
            foreach (var (connectionId, group) in taken)
            {
                await hub.Groups.RemoveFromGroupAsync(connectionId, group, ct);
            }

            if (removed) return;

            // Права изменились: соединения вышли из групп тикетов, и клиент должен войти в них заново,
            // уже с новой ролью (JoinTicket проверит права ещё раз)
            foreach (var connectionId in taken.Select(t => t.ConnectionId).Distinct())
            {
                await hub.Clients.Client(connectionId).SendAsync("rejoinRequired", ct);
            }
        });
}
