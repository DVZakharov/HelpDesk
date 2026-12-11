using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public static class UnassignTicketEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Снять исполнителя с тикета")]
    [Authorize(Policy = AuthPolicies.TenantStaff)]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverineDelete("/api/tickets/{id}/assignee")]
    public static async Task<Result<TicketResponse>> Delete(
        Guid id, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;

        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null) return Result<TicketResponse>.NotFound("Тикет не найден");
        if (!ticket.CanAssign()) return Result<TicketResponse>.Conflict("Тикет закрыт");
        if (ticket.AssigneeId is null)
            return Result<TicketResponse>.Ok(TicketResponse.From(
                ticket, await session.LoadSlaPolicyAsync(Guid.Parse(http.TenantId()), ct)));

        stream.AppendOne(new TicketUnassigned(me));

        return await session.SaveTicketChangeAsync(bus, Guid.Parse(http.TenantId()), id, [], ct);
    }
}
