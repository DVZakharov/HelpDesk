using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Infrastructure;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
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
    [WolverinePut("/api/tickets/{id}/status")]
    public static async Task<Result<Ticket>> Put(
        Guid id, ChangeTicketStatus cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;

        // Ожидаемая версия потока: если тикет изменили между чтением и записью, запись не пройдёт
        var stream = await session.Events.FetchForWriting<Ticket>(id, ct);
        var ticket = stream.Aggregate;

        if (ticket is null || !ticket.IsVisibleTo(me, http.IsStaff()))
        {
            return Result<Ticket>.NotFound("Тикет не найден");
        }
        if (!ticket.NextStatuses(http.IsStaff()).Contains(cmd.Status))
        {
            return !http.IsStaff() && cmd.Status != TicketStatus.Closed
                ? Result<Ticket>.Forbidden("Клиент может только закрыть свой тикет")
                : Result<Ticket>.Conflict($"Нельзя перейти из {ticket.Status} в {cmd.Status}");
        }

        stream.AppendOne(new TicketStatusChanged(cmd.Status, me));

        var tenantId = Guid.Parse(http.TenantId());
        var notes = await NotificationRecipients.FilterAsync(
            session, tenantId, NotificationRules.ForStatus(ticket, cmd.Status, me), ct);
        session.StoreObjects(notes);

        // В outbox, а не напрямую: уйдёт только после успешного коммита и не потеряется при сбое
        await bus.PublishAsync(new TicketChanged(tenantId, id));
        await bus.PublishNotificationsAsync(tenantId, notes);

        // Решённый тикет закроется сам, если им не займутся (см. TicketAutoClose)
        if (cmd.Status == TicketStatus.Resolved)
        {
            await bus.PublishAsync(new TicketResolved(id));
        }

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result<Ticket>.Conflict("Тикет только что изменили. Обновите страницу и повторите действие");
        }

        var updated = (await session.LoadAsync<Ticket>(id, ct))!;

        return Result<Ticket>.Ok(updated);
    }
}