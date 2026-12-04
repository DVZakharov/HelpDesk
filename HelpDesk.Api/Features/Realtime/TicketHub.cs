using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace HelpDesk.Api.Features.Realtime;

[Authorize]
public class TicketHub(IDocumentStore store, ConnectionTracker tracker) : Hub
{
    public static string PublicGroup(Guid tenantId, Guid ticketId) => $"{tenantId}:{ticketId}:public";
    public static string StaffGroup(Guid tenantId, Guid ticketId) => $"{tenantId}:{ticketId}:staff";
    public static string InboxGroup(Guid tenantId, string userId) => $"{tenantId}:inbox:{userId}";

    // Личный канал уведомлений пользователя в организации
    public async Task<bool> JoinInboxAsync(Guid tenantId, CancellationToken ct)
    {
        var userId = Context.User?.FindFirst("sub")?.Value;
        if (userId is null) return false;

        await using var session = store.QuerySession(tenantId.ToString());
        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId), ct);
        if (membership is null) return false;

        var group = InboxGroup(tenantId, userId);
        await Groups.AddToGroupAsync(Context.ConnectionId, group, ct);
        tracker.Add(userId, Context.ConnectionId, group);
        return true;
    }

    // Подписка на события тикета. Возвращает true, если доступ разрешён.
    public async Task<bool> JoinTicketAsync(Guid tenantId, Guid ticketId, CancellationToken ct)
    {
        var userId = Context.User?.FindFirst("sub")?.Value;
        if (userId is null) return false;

        await using var session = store.QuerySession(tenantId.ToString());

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId), ct);
        if (membership is null) return false;

        var staff = membership.Role is Roles.Admin or Roles.Agent;
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);
        if (ticket is null || (!staff && ticket.AuthorId != userId)) return false;

        var publicGroup = PublicGroup(tenantId, ticketId);
        await Groups.AddToGroupAsync(Context.ConnectionId, publicGroup, ct);
        tracker.Add(userId, Context.ConnectionId, publicGroup);

        if (staff)
        {
            var staffGroup = StaffGroup(tenantId, ticketId);
            await Groups.AddToGroupAsync(Context.ConnectionId, staffGroup, ct);
            tracker.Add(userId, Context.ConnectionId, staffGroup);
        }

        return true;
    }

    public async Task LeaveTicketAsync(Guid tenantId, Guid ticketId, CancellationToken ct)
    {
        var publicGroup = PublicGroup(tenantId, ticketId);
        var staffGroup = StaffGroup(tenantId, ticketId);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, publicGroup, ct);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, staffGroup, ct);
        tracker.Remove(Context.ConnectionId, publicGroup);
        tracker.Remove(Context.ConnectionId, staffGroup);
    }

    // «Печатает…»: нигде не сохраняется, уходит остальным участникам группы.
    // Слать можно только из соединения, которое сейчас состоит в группе тикета.
    public async Task TypingAsync(Guid tenantId, Guid ticketId, CancellationToken ct)
    {
        var publicGroup = PublicGroup(tenantId, ticketId);
        if (!tracker.Has(Context.ConnectionId, publicGroup)) return;

        await Clients.OthersInGroup(publicGroup).SendAsync("typing", new
        {
            ticketId,
            userId = Context.User!.FindFirst("sub")!.Value,
            name = Context.User.DisplayName()
        }, ct);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        tracker.RemoveConnection(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}