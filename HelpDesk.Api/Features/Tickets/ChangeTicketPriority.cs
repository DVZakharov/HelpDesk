using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public record ChangeTicketPriority(TicketPriority Priority);

public class ChangeTicketPriorityValidator : AbstractValidator<ChangeTicketPriority>
{
    public ChangeTicketPriorityValidator() => RuleFor(x => x.Priority).IsInEnum();
}

public static class ChangeTicketPriorityEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Изменить приоритет тикета (сотрудники)")]
    [Authorize(Policy = AuthPolicies.TenantStaff)]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverinePut("/api/tickets/{id}/priority")]
    public static async Task<Result<TicketResponse>> Put(
        Guid id, ChangeTicketPriority cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;

        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null) return Result<TicketResponse>.NotFound("Тикет не найден");
        if (!ticket.CanChangePriority()) return Result<TicketResponse>.Conflict("Тикет закрыт");
        if (ticket.Priority == cmd.Priority)
            return Result<TicketResponse>.Ok(TicketResponse.From(
                ticket, await session.LoadSlaPolicyAsync(Guid.Parse(http.TenantId()), ct)));

        stream.AppendOne(new TicketPriorityChanged(cmd.Priority, me));

        return await session.SaveTicketChangeAsync(bus, Guid.Parse(http.TenantId()), id, [], ct);
    }
}
