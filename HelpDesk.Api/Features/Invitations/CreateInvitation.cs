using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Invitations;

public record CreateInvitation(string Role);
public record InvitationCreated(Guid Code, DateTimeOffset ExpiresAt);

public class CreateInvitationValidator : AbstractValidator<CreateInvitation>
{
    public CreateInvitationValidator() =>
        RuleFor(x => x.Role)
            .Must(r => r is Roles.Admin or Roles.Agent or Roles.Client)
            .WithMessage("Роль должна быть admin, agent или client");
}

public static class CreateInvitationEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Создать приглашение в организацию")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Create)]
    [WolverinePost("/api/invitations")]
    public static async Task<Result<InvitationCreated>> Post(
        CreateInvitation cmd, ClaimsPrincipal user, HttpContext http, IDocumentSession session, CancellationToken ct)
    {
        var code = Guid.NewGuid();   // случайный (не привязанный ко времени) код
        var expires = DateTimeOffset.UtcNow.AddDays(7);

        session.Store(new Invitation(code, Guid.Parse(http.TenantId()), cmd.Role, user.FindFirstValue("sub")!, expires, null));
        await session.SaveChangesAsync(ct);

        return Result<InvitationCreated>.Created(new InvitationCreated(code, expires));
    }
}