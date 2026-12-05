using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public record CreateTicket(string Subject, string Description, TicketPriority? Priority);
public record TicketCreatedResponse(Guid Id);

public class CreateTicketValidator : AbstractValidator<CreateTicket>
{
    public CreateTicketValidator()
    {
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(5000);
        RuleFor(x => x.Priority).IsInEnum();
    }
}

public static class CreateTicketEndpoint
{
    [Tags("Тикеты")]
    [EndpointSummary("Создать тикет")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [EnableRateLimiting(RateLimitPolicies.Create)]
    [WolverinePost("/api/tickets")]
    public static async Task<Result<TicketCreatedResponse>> Post(CreateTicket cmd, ClaimsPrincipal user, HttpContext http, 
        IDocumentSession session, TicketNotifier notifier, CancellationToken ct)
    {
        var id = Guid.CreateVersion7();   // сортируемый по времени Guid
        var me = user.FindFirstValue("sub")!;
        var tenantId = Guid.Parse(http.TenantId());
        var subject = cmd.Subject.Trim();

        session.Events.StartStream<Ticket>(id, new TicketCreated(
            subject,
            cmd.Description.Trim(),
            cmd.Priority ?? TicketPriority.Normal,
            me,
            user.DisplayName()));

        var staff = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId && (m.Role == Roles.Admin || m.Role == Roles.Agent))
            .ToListAsync(ct);
        var notes = NotificationRules.ForTicketCreated(id, subject, me, user.DisplayName(), staff.Select(m => m.UserId));
        session.StoreObjects(notes);

        await session.SaveChangesAsync(ct);
        await notifier.NotificationsCreatedAsync(tenantId, notes, ct);

        return Result<TicketCreatedResponse>.Created(new TicketCreatedResponse(id));
    }
}