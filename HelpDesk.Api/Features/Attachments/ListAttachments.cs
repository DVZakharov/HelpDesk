using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public static class ListAttachmentsEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Вложения тикета")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/attachments")]
    public static async Task<Result<List<Attachment>>> Get(
        Guid ticketId, ClaimsPrincipal user, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<List<Attachment>>.NotFound("Тикет не найден");

        var items = await session.Query<Attachment>()
            .Where(a => a.TicketId == ticketId && a.Uploaded)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync(ct);

        return Result<List<Attachment>>.Ok([.. items]);
    }
}