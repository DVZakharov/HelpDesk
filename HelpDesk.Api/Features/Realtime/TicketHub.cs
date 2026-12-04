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

    [HubMethodName("JoinInbox")]
    public async Task<bool> JoinInboxAsync(Guid tenantId)
    {
        var ct = Context.ConnectionAborted;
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

    [HubMethodName("JoinTicket")]
    public async Task<bool> JoinTicketAsync(Guid tenantId, Guid ticketId)
    {
        var ct = Context.ConnectionAborted;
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

    [HubMethodName("LeaveTicket")]
    public async Task LeaveTicketAsync(Guid tenantId, Guid ticketId)
    {
        var ct = Context.ConnectionAborted;
        var publicGroup = PublicGroup(tenantId, ticketId);
        var staffGroup = StaffGroup(tenantId, ticketId);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, publicGroup, ct);
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, staffGroup, ct);
        tracker.Remove(Context.ConnectionId, publicGroup);
        tracker.Remove(Context.ConnectionId, staffGroup);
    }

    [HubMethodName("Typing")]
    public async Task TypingAsync(Guid tenantId, Guid ticketId)
    {
        var publicGroup = PublicGroup(tenantId, ticketId);
        if (!tracker.Has(Context.ConnectionId, publicGroup)) return;

        await Clients.OthersInGroup(publicGroup).SendAsync("typing", new
        {
            ticketId,
            userId = Context.User!.FindFirst("sub")!.Value,
            name = Context.User.DisplayName()
        }, Context.ConnectionAborted);
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        tracker.RemoveConnection(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}