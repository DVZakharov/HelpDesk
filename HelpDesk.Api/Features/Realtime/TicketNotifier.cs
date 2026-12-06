using HelpDesk.Api.Features.Attachments;
using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tickets;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

// Отправка событий SignalR. Вызывается из RealtimeHandler уже после коммита: при сбое исключение уходит
// в Wolverine, и сообщение обрабатывается заново
public class TicketNotifier(IHubContext<TicketHub> hub, ConnectionTracker tracker)
{
    public Task CommentAddedAsync(Guid tenantId, TicketComment comment, CancellationToken ct)
    {
        var group = comment.Internal
            ? TicketHub.StaffGroup(tenantId, comment.TicketId)
            : TicketHub.PublicGroup(tenantId, comment.TicketId);
        return hub.Clients.Group(group).SendAsync("commentAdded", comment, ct);
    }

    public Task TicketUpdatedAsync(Guid tenantId, Ticket ticket, CancellationToken ct) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, ticket.Id)).SendAsync("ticketUpdated", ticket, ct);

    public Task AttachmentAddedAsync(Guid tenantId, Attachment attachment, CancellationToken ct) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, attachment.TicketId)).SendAsync("attachmentAdded", attachment, ct);

    public Task NotificationsCreatedAsync(Guid tenantId, IEnumerable<Notification> items, CancellationToken ct) =>
        Task.WhenAll(items.Select(n =>
            hub.Clients.Group(TicketHub.InboxGroup(tenantId, n.UserId)).SendAsync("notification", n, ct)));

    // Применяется на каждом экземпляре API к его собственным соединениям (подписки хранятся в памяти экземпляра),
    // см. MembershipBroadcaster. Группы и рассылки по ним работают между экземплярами через backplane
    public async Task DropConnectionsAsync(Guid tenantId, string userId, bool removed, CancellationToken ct)
    {
        var taken = tracker.Take(userId, tenantId, includeInbox: removed);

        try
        {
            if (removed)
            {
                // Пользователя удалили: сообщаем его соединениям напрямую, пока они ещё не отключены от групп
                var inboxes = taken.Where(t => t.Group.Contains(":inbox:", StringComparison.Ordinal))
                    .Select(t => t.ConnectionId).Distinct();
                foreach (var connectionId in inboxes)
                {
                    await hub.Clients.Client(connectionId).SendAsync("membershipRemoved", new { tenantId }, ct);
                }
            }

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
        }
        catch
        {
            // Возвращаем подписки, иначе повтор не найдёт их и пользователь остался бы в группах со старыми правами
            foreach (var (connectionId, group) in taken)
            {
                tracker.Add(userId, connectionId, group);
            }

            throw;
        }
    }
}
