using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

[Authorize]
public class TicketHub(IDocumentStore store) : Hub
{
    public static string PublicGroup(Guid tenantId, Guid ticketId) => $"{tenantId}:{ticketId}:public";
    public static string StaffGroup(Guid tenantId, Guid ticketId) => $"{tenantId}:{ticketId}:staff";

    private static string JoinedKey(Guid ticketId) => $"joined:{ticketId}";

    // Подписка на события тикета. Возвращает true, если доступ разрешён.
    public async Task<bool> JoinTicket(Guid tenantId, Guid ticketId)
    {
        var userId = Context.User?.FindFirst("sub")?.Value;
        if (userId is null) return false;

        await using var session = store.QuerySession(tenantId.ToString());

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId));
        if (membership is null) return false;

        var staff = membership.Role is Roles.Admin or Roles.Agent;
        var ticket = await session.LoadAsync<Ticket>(ticketId);
        if (ticket is null || (!staff && ticket.AuthorId != userId)) return false;

        await Groups.AddToGroupAsync(Context.ConnectionId, PublicGroup(tenantId, ticketId));
        if (staff)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffGroup(tenantId, ticketId));
        }

        Context.Items[JoinedKey(ticketId)] = true;   // запоминаем, что проверка пройдена
        return true;
    }

    public async Task LeaveTicket(Guid tenantId, Guid ticketId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, PublicGroup(tenantId, ticketId));
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, StaffGroup(tenantId, ticketId));
        Context.Items.Remove(JoinedKey(ticketId));
    }

    // «Печатает…»: нигде не сохраняется, уходит остальным участникам группы
    public async Task Typing(Guid tenantId, Guid ticketId)
    {
        if (!Context.Items.ContainsKey(JoinedKey(ticketId))) return;   // без JoinTicket слать нельзя

        await Clients.OthersInGroup(PublicGroup(tenantId, ticketId)).SendAsync("typing", new
        {
            ticketId,
            userId = Context.User!.FindFirst("sub")!.Value,
            name = Context.User.DisplayName()
        });
    }
}