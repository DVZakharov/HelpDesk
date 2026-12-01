using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Comments;

// Документ для запросов (рядом с событием CommentAdded)
public record TicketComment(
    Guid Id, Guid TicketId, string AuthorId, string AuthorName,
    string Text, bool Internal, DateTimeOffset CreatedAt);

public record AddComment(string Text, bool Internal = false);

public class AddCommentValidator : AbstractValidator<AddComment>
{
    public AddCommentValidator() => RuleFor(x => x.Text).NotEmpty().MaximumLength(5000);
}

public static class AddCommentEndpoint
{
    [Tags("Комментарии")]
    [EndpointSummary("Добавить комментарий (internal=true: внутренняя заметка, только для сотрудников)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<TicketComment>> Post(
        Guid ticketId, AddComment cmd, ClaimsPrincipal user, HttpContext http, IDocumentSession session, TicketNotifier notifier)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadAsync<Ticket>(ticketId);

        // Чужой тикет для клиента неотличим от несуществующего
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != me))
            return Result<TicketComment>.NotFound("Тикет не найден");
        if (cmd.Internal && !http.IsStaff())
            return Result<TicketComment>.Forbidden("Внутренние заметки доступны только сотрудникам");
        if (ticket.Status == TicketStatus.Closed)
            return Result<TicketComment>.Conflict("Тикет закрыт, комментарии недоступны");

        var comment = new TicketComment(
            Guid.CreateVersion7(), ticketId, me, user.DisplayName(),
            cmd.Text.Trim(), cmd.Internal, DateTimeOffset.UtcNow);

        // Событие (история) и документ (запросы) пишутся в одной транзакции
        session.Events.Append(ticketId,
            new CommentAdded(comment.Id, me, comment.AuthorName, comment.Text, comment.Internal));
        session.Store(comment);
        await session.SaveChangesAsync();
        await notifier.CommentAdded(Guid.Parse(http.TenantId()), comment);

        return Result<TicketComment>.Created(comment);
    }
}

public static class ListCommentsEndpoint
{
    [Tags("Комментарии")]
    [EndpointSummary("Комментарии тикета (клиент не видит внутренние заметки)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<Paged<TicketComment>>> Get(
        Guid ticketId, int? page, int? pageSize,
        ClaimsPrincipal user, HttpContext http, IQuerySession session)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<Paged<TicketComment>>.NotFound("Тикет не найден");

        var p = Math.Max(page ?? 1, 1);
        var size = Math.Clamp(pageSize ?? 50, 1, 200);

        var query = session.Query<TicketComment>().Where(c => c.TicketId == ticketId);
        if (!http.IsStaff())
        {
            query = query.Where(c => !c.Internal);
        }

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(c => c.CreatedAt)   // переписка читается сверху вниз
            .Skip((p - 1) * size)
            .Take(size)
            .ToListAsync();

        return Result<Paged<TicketComment>>.Ok(new Paged<TicketComment>(items, total, p, size));
    }
}