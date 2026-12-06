using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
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
    [WolverinePut("/api/tickets/{id}/assignee")]
    public static async Task<Result<Ticket>> Put(
        Guid id, AssignTicket cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var tenantId = Guid.Parse(http.TenantId());

        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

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

        stream.AppendMany(events);
        notes = await NotificationRecipients.FilterAsync(session, tenantId, notes, ct);
        session.StoreObjects(notes);

        await bus.PublishAsync(new TicketChanged(tenantId, id));
        await bus.PublishNotificationsAsync(tenantId, notes);

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result<Ticket>.Conflict("Тикет только что изменили. Обновите страницу и повторите действие");
        }

        var updated = (await session.LoadAsync<Ticket>(id, ct))!;

        return Result<Ticket>.Ok(updated);
    }
}