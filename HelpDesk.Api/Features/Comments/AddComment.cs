using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Comments;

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
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverinePost("/api/tickets/{ticketId}/comments")]
    public static async Task<Result<TicketComment>> Post(
        Guid ticketId, AddComment cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);

        if (ticket is null)
            return Result<TicketComment>.NotFound("Тикет не найден");
        if (cmd.Internal && !http.IsStaff())
            return Result<TicketComment>.Forbidden("Внутренние заметки доступны только сотрудникам");
        if (!ticket.CanComment())
            return Result<TicketComment>.Conflict("Тикет закрыт, комментарии недоступны");

        var comment = new TicketComment(
            Guid.CreateVersion7(), ticketId, me, user.DisplayName(),
            cmd.Text.Trim(), cmd.Internal, DateTimeOffset.UtcNow);

        session.Events.Append(ticketId,
            new CommentAdded(comment.Id, me, comment.AuthorName, comment.Text, comment.Internal));

        var tenantId = Guid.Parse(http.TenantId());
        await bus.PublishAsync(new CommentPosted(tenantId, comment.Id));
        await session.StageNotificationsAsync(bus, tenantId, NotificationRules.ForComment(ticket, comment), ct);

        await session.SaveChangesAsync(ct);

        comment = await session.LoadAsync<TicketComment>(comment.Id, ct) ?? comment;

        return Result<TicketComment>.Created(comment);
    }
}