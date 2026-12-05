using System.Security.Claims;
using HelpDesk.Api.Infrastructure;
using Marten;

namespace HelpDesk.Api.Features.Tickets;

public static class TicketAccess
{
    // Единое место проверки доступа к тикету: чужой тикет и несуществующий неотличимы (оба дают null, то есть 404)
    public static async Task<Ticket?> LoadVisibleTicketAsync(
        this IQuerySession session, Guid ticketId, ClaimsPrincipal user, HttpContext http, CancellationToken ct)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);
        return ticket is not null && ticket.IsVisibleTo(user.FindFirstValue("sub"), http.IsStaff()) ? ticket : null;
    }
}
