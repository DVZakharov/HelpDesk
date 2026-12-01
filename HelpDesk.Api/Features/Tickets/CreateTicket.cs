using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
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
    [WolverinePost("/api/tickets")]
    public static async Task<Result<TicketCreatedResponse>> Post(
        CreateTicket cmd, ClaimsPrincipal user, IDocumentSession session)
    {
        var id = Guid.CreateVersion7();   // сортируемый по времени Guid

        session.Events.StartStream<Ticket>(id, new TicketCreated(
            cmd.Subject.Trim(),
            cmd.Description.Trim(),
            cmd.Priority ?? TicketPriority.Normal,
            user.FindFirstValue("sub")!,
            user.DisplayName()));

        await session.SaveChangesAsync();
        return Result<TicketCreatedResponse>.Created(new TicketCreatedResponse(id));
    }
}