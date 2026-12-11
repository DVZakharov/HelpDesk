using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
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
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverinePut("/api/tickets/{id}/status")]
    public static async Task<Result<TicketResponse>> Put(
        Guid id, ChangeTicketStatus cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;

        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null || !ticket.IsVisibleTo(me, http.IsStaff()))
        {
            return Result<TicketResponse>.NotFound("Тикет не найден");
        }
        if (!ticket.NextStatuses(http.IsStaff()).Contains(cmd.Status))
        {
            return !http.IsStaff() && cmd.Status != TicketStatus.Closed
                ? Result<TicketResponse>.Forbidden("Клиент может только закрыть свой тикет")
                : Result<TicketResponse>.Conflict($"Нельзя перейти из {ticket.Status} в {cmd.Status}");
        }

        stream.AppendOne(new TicketStatusChanged(cmd.Status, me));

        if (cmd.Status == TicketStatus.Resolved)
        {
            await bus.PublishAsync(new TicketResolved(id));
        }
        else if (cmd.Status == TicketStatus.Waiting)
        {
            await bus.PublishAsync(new TicketAwaitingClient(id));
        }

        return await session.SaveTicketChangeAsync(bus, Guid.Parse(http.TenantId()), id,
            NotificationRules.ForStatus(ticket, cmd.Status, me), ct);
    }
}