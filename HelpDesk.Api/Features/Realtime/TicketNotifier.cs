using HelpDesk.Api.Features.Attachments;
using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Tickets;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

public class TicketNotifier(IHubContext<TicketHub> hub)
{
    // Внутренняя заметка идёт только сотрудникам, обычный комментарий всем участникам тикета
    public Task CommentAdded(Guid tenantId, TicketComment comment)
    {
        var group = comment.Internal
            ? TicketHub.StaffGroup(tenantId, comment.TicketId)
            : TicketHub.PublicGroup(tenantId, comment.TicketId);
        return hub.Clients.Group(group).SendAsync("commentAdded", comment);
    }

    // Статус или исполнитель изменились: в тикете нет секретных полей, шлём всем
    public Task TicketUpdated(Guid tenantId, Ticket ticket) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, ticket.Id)).SendAsync("ticketUpdated", ticket);
    
    public Task AttachmentAdded(Guid tenantId, Attachment attachment) =>
        hub.Clients.Group(TicketHub.PublicGroup(tenantId, attachment.TicketId)).SendAsync("attachmentAdded", attachment);
}