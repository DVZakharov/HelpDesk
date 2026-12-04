using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Comments;

public static class ListCommentsEndpoint
{
    [Tags("Комментарии")]
    [EndpointSummary("Комментарии тикета (клиент не видит внутренние заметки)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<Paged<TicketComment>>> Get(
        Guid ticketId, int? page, int? pageSize,
        ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<Paged<TicketComment>>.NotFound("Тикет не найден");

        var p = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 50, 1, 200);

        var query = session.Query<TicketComment>().Where(c => c.TicketId == ticketId);
        if (!http.IsStaff())
        {
            query = query.Where(c => !c.Internal);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.CreatedAt)
            .Skip((p - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return Result<Paged<TicketComment>>.Ok(new Paged<TicketComment>(items, total, p, size));
    }
}