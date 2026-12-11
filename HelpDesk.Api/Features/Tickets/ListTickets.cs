using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public static class ListTicketsEndpoint
{
    private const string SearchLanguage = "russian";

    [Tags("Тикеты")]
    [EndpointSummary("Список тикетов: поиск (q), фильтры по статусу и приоритету, mine=true (назначенные мне), пагинация")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets")]
    public static async Task<Result<Paged<TicketResponse>>> Get(
        string? q, TicketStatus? status, TicketPriority? priority, bool? mine, int? page, int? pageSize,
        ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var p = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 20, 1, 100);
        var me = user.FindFirstValue("sub")!;

        IQueryable<Ticket> query = session.Query<Ticket>();

        if (!http.IsStaff())
        {
            query = query.Where(t => t.AuthorId == me);
        }
        else if (mine == true)
        {
            query = query.Where(t => t.AssigneeId == me);
        }

        if (status is { } s)
        {
            query = query.Where(t => t.Status == s);
        }
        if (priority is { } pr)
        {
            query = query.Where(t => t.Priority == pr);
        }

        var term = q?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            if (term.Length > 200) term = term[..200];
            query = query.Where(t => t.WebStyleSearch(term, SearchLanguage));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.UpdatedAt)
            .Skip((p - 1) * size)
            .Take(size)
            .ToListAsync(ct);

        var now = DateTimeOffset.UtcNow;
        var policy = await session.LoadSlaPolicyAsync(Guid.Parse(http.TenantId()), ct);
        return Result<Paged<TicketResponse>>.Ok(
            new Paged<TicketResponse>([.. items.Select(t => TicketResponse.From(t, now, policy))], total, p, size));
    }
}