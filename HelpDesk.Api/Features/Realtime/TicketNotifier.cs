using HelpDesk.Api.Features.Attachments;
using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tickets;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

public class TicketNotifier(IHubContext<TicketHub> hub, ConnectionTracker tracker)
{
    public Task CommentAddedAsync(Guid tenantId, TicketComment comment, CancellationToken ct)
    {
        var group = comment.Internal
            ? TicketHub.StaffGroup(tenantId, comment.TicketId)
            : TicketHub.PublicGroup(tenantId, comment.TicketId);
        return hub.Clients.Group(group).SendAsync("commentAdded", comment, ct);
    }

    public Task TicketUpdatedAsync(Guid tenantId, Ticket ticket, SlaPolicy policy, CancellationToken ct) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, ticket.Id)).SendAsync("ticketUpdated", TicketResponse.From(ticket, policy), ct);

    public Task AttachmentAddedAsync(Guid tenantId, Attachment attachment, CancellationToken ct) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, attachment.TicketId)).SendAsync("attachmentAdded", attachment, ct);

    public Task NotificationsCreatedAsync(Guid tenantId, IEnumerable<Notification> items, CancellationToken ct) =>
        Task.WhenAll(items.Select(n =>
            hub.Clients.Group(TicketHub.InboxGroup(tenantId, n.UserId)).SendAsync("notification", n, ct)));

    public async Task DropConnectionsAsync(Guid tenantId, string userId, bool removed, CancellationToken ct)
    {
        var taken = tracker.Take(userId, tenantId, includeInbox: removed);

        try
        {
            if (removed)
            {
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

            foreach (var connectionId in taken.Select(t => t.ConnectionId).Distinct())
            {
                await hub.Clients.Client(connectionId).SendAsync("rejoinRequired", ct);
            }
        }
        catch
        {
            foreach (var (connectionId, group) in taken)
            {
                tracker.Add(userId, connectionId, group);
            }

            throw;
        }
    }
}
