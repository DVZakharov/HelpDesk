using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public static class GetTicketEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Получить тикет")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{id}")]
    public static async Task<Result<TicketResponse>> Get(Guid id, ClaimsPrincipal user, HttpContext http, 
        IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadVisibleTicketAsync(id, user, http, ct);
        if (ticket is null) return Result<TicketResponse>.NotFound("Тикет не найден");

        var policy = await session.LoadSlaPolicyAsync(Guid.Parse(http.TenantId()), ct);
        return Result<TicketResponse>.Ok(TicketResponse.From(ticket, policy));
    }
}