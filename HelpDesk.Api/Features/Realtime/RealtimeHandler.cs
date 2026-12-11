using HelpDesk.Api.Features.Attachments;
using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;
using Marten;

namespace HelpDesk.Api.Features.Realtime;

public static class RealtimeHandler
{
    public static async Task Handle(TicketChanged msg, IDocumentStore store, TicketNotifier notifier, CancellationToken ct)
    {
        await using var session = store.QuerySession(msg.TenantId.ToString());
        var ticket = await session.LoadAsync<Ticket>(msg.TicketId, ct);
        if (ticket is not null)
            await notifier.TicketUpdatedAsync(msg.TenantId, ticket, await session.LoadSlaPolicyAsync(msg.TenantId, ct), ct);
    }

    public static async Task Handle(CommentPosted msg, IDocumentStore store, TicketNotifier notifier, CancellationToken ct)
    {
        await using var session = store.QuerySession(msg.TenantId.ToString());
        var comment = await session.LoadAsync<TicketComment>(msg.CommentId, ct);
        if (comment is not null)
            await notifier.CommentAddedAsync(msg.TenantId, comment, ct);
    }

    public static async Task Handle(AttachmentUploaded msg, IDocumentStore store, TicketNotifier notifier, CancellationToken ct)
    {
        await using var session = store.QuerySession(msg.TenantId.ToString());
        var attachment = await session.LoadAsync<Attachment>(msg.AttachmentId, ct);
        if (attachment is not null)
            await notifier.AttachmentAddedAsync(msg.TenantId, attachment, ct);
    }

    public static async Task Handle(NotificationsCreated msg, IDocumentStore store, TicketNotifier notifier, CancellationToken ct)
    {
        await using var session = store.QuerySession(msg.TenantId.ToString());
        var notes = await session.LoadManyAsync<Notification>(ct, msg.NotificationIds);
        if (notes.Count > 0)
            await notifier.NotificationsCreatedAsync(msg.TenantId, notes, ct);
    }

    public static Task Handle(MembershipChanged msg, MembershipBroadcaster broadcaster, CancellationToken ct) =>
        broadcaster.PublishAsync(msg.TenantId, msg.UserId, msg.Removed, ct);
}
