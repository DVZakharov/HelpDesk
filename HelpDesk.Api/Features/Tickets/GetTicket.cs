using System.Security.Claims;
using HelpDesk.Api.Common;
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

        return ticket is null
            ? Result<TicketResponse>.NotFound("Тикет не найден")
            : Result<TicketResponse>.Ok(TicketResponse.From(ticket));
    }
}