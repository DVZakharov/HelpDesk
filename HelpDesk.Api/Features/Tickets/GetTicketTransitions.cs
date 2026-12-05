using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public static class GetTicketTransitionsEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Статусы, в которые текущий пользователь может перевести тикет")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{id}/transitions")]
    public static async Task<Result<List<TicketStatus>>> Get(Guid id, ClaimsPrincipal user, HttpContext http,
        IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadVisibleTicketAsync(id, user, http, ct);

        return ticket is null
            ? Result<List<TicketStatus>>.NotFound("Тикет не найден")
            : Result<List<TicketStatus>>.Ok([.. ticket.NextStatuses(http.IsStaff())]);
    }
}
