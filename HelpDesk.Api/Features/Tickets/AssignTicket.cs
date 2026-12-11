using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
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
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverinePut("/api/tickets/{id}/assignee")]
    public static async Task<Result<TicketResponse>> Put(
        Guid id, AssignTicket cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var tenantId = Guid.Parse(http.TenantId());

        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null) return Result<TicketResponse>.NotFound("Тикет не найден");
        if (!ticket.CanAssign()) return Result<TicketResponse>.Conflict("Тикет закрыт");

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, cmd.AgentId), ct);
        if (membership is null || membership.Role is not (Roles.Agent or Roles.Admin))
        {
            return Result<TicketResponse>.BadRequest("Назначить можно только агента или админа этой организации");
        }

        if (ticket.AssigneeId == cmd.AgentId)
            return Result<TicketResponse>.Ok(TicketResponse.From(ticket, await session.LoadSlaPolicyAsync(tenantId, ct)));

        var events = new List<object> { new TicketAssigned(cmd.AgentId, membership.DisplayName, me) };
        var notes = NotificationRules.ForAssigned(ticket, cmd.AgentId, me);

        if (ticket.Status == TicketStatus.Open)
        {
            events.Add(new TicketStatusChanged(TicketStatus.InProgress, me));
            notes.AddRange(NotificationRules.ForStatus(ticket, TicketStatus.InProgress, me, authorOnly: true));
        }

        stream.AppendMany(events);

        return await session.SaveTicketChangeAsync(bus, tenantId, id, notes, ct);
    }
}