using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public static class GetTicketsEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Список тикетов (фильтр по статусу, пагинация)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets")]
    public static async Task<Result<Paged<Ticket>>> Get(TicketStatus? status, int? page, int? pageSize,
        ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var p = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 20, 1, 100);

        IQueryable<Ticket> query = session.Query<Ticket>();

        if (!http.IsStaff())   // клиент видит только свои тикеты
        {
            var me = user.FindFirstValue("sub")!;
            query = query.Where(t => t.AuthorId == me);
        }
        if (status is { } s)
        {
            query = query.Where(t => t.Status == s);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.UpdatedAt)
            .Skip((p - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        return Result<Paged<Ticket>>.Ok(new Paged<Ticket>(items, total, p, size));
    }
}