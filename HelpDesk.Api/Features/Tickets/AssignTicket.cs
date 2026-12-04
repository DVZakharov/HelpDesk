using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public record AssignTicket(string AgentId);

public class AssignTicketValidator : AbstractValidator<AssignTicket>
{
    public AssignTicketValidator() => RuleFor(x => x.AgentId).NotEmpty().MaximumLength(100);
}

public static class AssignTicketEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Назначить агента")]
    [Authorize(Policy = AuthPolicies.TenantStaff)]
    [WolverinePut("/api/tickets/{id}/assignee")]
    public static async Task<Result<Ticket>> Put(
        Guid id, AssignTicket cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, TicketNotifier notifier, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var tenantId = Guid.Parse(http.TenantId());
        var ticket = await session.LoadAsync<Ticket>(id, ct);

        if (ticket is null) return Result<Ticket>.NotFound("Тикет не найден");
        if (ticket.Status == TicketStatus.Closed) return Result<Ticket>.Conflict("Тикет закрыт");

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, cmd.AgentId), ct);
        if (membership is null || membership.Role is not (Roles.Agent or Roles.Admin))
        {
            return Result<Ticket>.BadRequest("Назначить можно только агента или админа этой организации");
        }

        if (ticket.AssigneeId == cmd.AgentId) return Result<Ticket>.Ok(ticket);   // уже назначен

        var events = new List<object> { new TicketAssigned(cmd.AgentId, membership.DisplayName, me) };
        var notes = NotificationRules.ForAssigned(ticket, cmd.AgentId, me);

        if (ticket.Status == TicketStatus.Open)
        {
            events.Add(new TicketStatusChanged(TicketStatus.InProgress, me));
            notes.AddRange(NotificationRules.ForStatus(ticket, TicketStatus.InProgress, me, authorOnly: true));
        }

        session.Events.Append(id, [.. events]);
        session.StoreObjects(notes);
        await session.SaveChangesAsync(ct);

        var updated = (await session.LoadAsync<Ticket>(id, ct))!;
        await notifier.TicketUpdatedAsync(tenantId, updated, ct);
        await notifier.NotificationsCreatedAsync(tenantId, notes, ct);

        return Result<Ticket>.Ok(updated);
    }
}