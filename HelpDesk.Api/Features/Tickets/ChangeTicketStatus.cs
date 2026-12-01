using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public record ChangeTicketStatus(TicketStatus Status);

public class ChangeTicketStatusValidator : AbstractValidator<ChangeTicketStatus>
{
    public ChangeTicketStatusValidator() => RuleFor(x => x.Status).IsInEnum();
}

public static class ChangeTicketStatusEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Сменить статус тикета")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePut("/api/tickets/{id}/status")]
    public static async Task<Result<Ticket>> Put(
        Guid id, ChangeTicketStatus cmd, ClaimsPrincipal user, HttpContext http, IDocumentSession session, TicketNotifier notifier)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadAsync<Ticket>(id);

        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != me))
        {
            return Result<Ticket>.NotFound("Тикет не найден");
        }
        if (!http.IsStaff() && cmd.Status != TicketStatus.Closed)
        {
            return Result<Ticket>.Forbidden("Клиент может только закрыть свой тикет");
        }
        if (!ticket.CanMoveTo(cmd.Status))
        {
            return Result<Ticket>.Conflict($"Нельзя перейти из {ticket.Status} в {cmd.Status}");
        }

        session.Events.Append(id, new TicketStatusChanged(cmd.Status, me));
        await session.SaveChangesAsync();

        var updated = (await session.LoadAsync<Ticket>(id))!;
        await notifier.TicketUpdated(Guid.Parse(http.TenantId()), updated);
        return Result<Ticket>.Ok(updated);
    }
}