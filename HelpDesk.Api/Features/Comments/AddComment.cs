using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Comments;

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
        Guid ticketId, AddComment cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, TicketNotifier notifier, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);

        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != me))
            return Result<TicketComment>.NotFound("Тикет не найден");
        if (cmd.Internal && !http.IsStaff())
            return Result<TicketComment>.Forbidden("Внутренние заметки доступны только сотрудникам");
        if (ticket.Status == TicketStatus.Closed)
            return Result<TicketComment>.Conflict("Тикет закрыт, комментарии недоступны");

        var comment = new TicketComment(
            Guid.CreateVersion7(), ticketId, me, user.DisplayName(),
            cmd.Text.Trim(), cmd.Internal, DateTimeOffset.UtcNow);

        session.Events.Append(ticketId,
            new CommentAdded(comment.Id, me, comment.AuthorName, comment.Text, comment.Internal));
        session.Store(comment);

        var notes = NotificationRules.ForComment(ticket, comment);
        session.StoreObjects(notes);
        await session.SaveChangesAsync(ct);

        var tenantId = Guid.Parse(http.TenantId());
        await notifier.CommentAddedAsync(tenantId, comment, ct);
        await notifier.NotificationsCreatedAsync(tenantId, notes, ct);

        return Result<TicketComment>.Created(comment);
    }
}