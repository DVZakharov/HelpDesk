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
    [EndpointSummary("Комментарии тикета, последние первыми по pageSize; before: время самого раннего загруженного, чтобы получить более ранние (клиент не видит внутренние заметки)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<Paged<TicketComment>>> Get(
        string? before, int? pageSize,
        Guid ticketId, ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);
        if (ticket is null)
            return Result<Paged<TicketComment>>.NotFound("Тикет не найден");

        var size = Math.Clamp(pageSize ?? 50, 1, 200);

        var all = session.Query<TicketComment>().Where(c => c.TicketId == ticketId);
        if (!http.IsStaff())
        {
            all = all.Where(c => !c.Internal);
        }

        // Последние комментарии; более ранние подгружаются по курсору before (время самого раннего из уже загруженных)
        var page = all;
        if (!string.IsNullOrEmpty(before))
        {
            if (!DateTimeOffset.TryParse(before, null, System.Globalization.DateTimeStyles.RoundtripKind, out var cursor))
                return Result<Paged<TicketComment>>.BadRequest("Неверное значение before");
            page = page.Where(c => c.CreatedAt < cursor);
        }

        var total = await all.CountAsync(ct);
        var items = await page
            .OrderByDescending(c => c.CreatedAt)
            .Take(size)
            .ToListAsync(ct);
        items.Reverse();   // в ответе от старых к новым

        return Result<Paged<TicketComment>>.Ok(new Paged<TicketComment>(items, total, 1, size));
    }
}
