using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Comments;

// Страница комментариев при курсорной пагинации (номера страницы нет: комментарии могут добавляться, пока их листают).
// Total: сколько всего комментариев видно пользователю; PageSize: сколько запрошено на самом деле (после ограничения 1-200);
// NextBefore: значение параметра before для следующего запроса, null, если более ранних комментариев больше нет
public record CommentsPage(IReadOnlyList<TicketComment> Items, int Total, int PageSize, string? NextBefore);

public static class ListCommentsEndpoint
{
    [Tags("Комментарии")]
    [EndpointSummary("Комментарии тикета, последние pageSize штук (1-200, по умолчанию 50); более ранние запрашивайте с before=nextBefore из ответа, пока nextBefore не станет null (клиент не видит внутренние заметки)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<CommentsPage>> Get(
        string? before, int? pageSize,
        Guid ticketId, ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);
        if (ticket is null)
            return Result<CommentsPage>.NotFound("Тикет не найден");

        var size = Math.Clamp(pageSize ?? 50, 1, 200);

        var all = session.Query<TicketComment>().Where(c => c.TicketId == ticketId);
        if (!http.IsStaff())
        {
            all = all.Where(c => !c.Internal);
        }

        var page = all;
        if (!string.IsNullOrEmpty(before))
        {
            if (!DateTimeOffset.TryParse(before, null, System.Globalization.DateTimeStyles.RoundtripKind, out var cursor))
                return Result<CommentsPage>.BadRequest("Неверное значение before");
            page = page.Where(c => c.CreatedAt < cursor);
        }

        var total = await all.CountAsync(ct);

        // Берём на одну запись больше запрошенного: так без второго запроса видно, есть ли ещё более ранние
        var found = await page
            .OrderByDescending(c => c.CreatedAt)
            .Take(size + 1)
            .ToListAsync(ct);

        var hasMore = found.Count > size;
        var items = found.Take(size).Reverse().ToList();   // внутри страницы от старых к новым
        var nextBefore = hasMore ? items[0].CreatedAt.ToString("O") : null;

        return Result<CommentsPage>.Ok(new CommentsPage(items, total, size, nextBefore));
    }
}
