using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Members;

public record CreateInvitation(string Role);
public record InvitationCreated(Guid Code, DateTimeOffset ExpiresAt);
public record JoinedTenant(Guid TenantId, string Slug, string Name, string Role);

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
    [WolverinePost("/api/invitations")]
    public static async Task<Result<InvitationCreated>> Post(
        CreateInvitation cmd, ClaimsPrincipal user, HttpContext http, IDocumentSession session)
    {
        var code = Guid.CreateVersion7();
        var expires = DateTimeOffset.UtcNow.AddDays(7);

        session.Store(new Invitation(code, Guid.Parse(http.TenantId()), cmd.Role, user.FindFirstValue("sub")!, expires, null));
        await session.SaveChangesAsync();

        return Result<InvitationCreated>.Created(new InvitationCreated(code, expires));
    }
}

public static class AcceptInvitationEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Принять приглашение (заголовок X-Tenant-Id не нужен)")]
    [Authorize]
    [WolverinePost("/api/invitations/{code}/accept")]
    public static async Task<Result<JoinedTenant>> Post(Guid code, ClaimsPrincipal user, IDocumentSession session)
    {
        var userId = user.FindFirstValue("sub")!;

        var invitation = await session.LoadAsync<Invitation>(code);
        if (invitation is null) return Result<JoinedTenant>.NotFound("Приглашение не найдено");
        if (invitation.UsedBy is not null) return Result<JoinedTenant>.Conflict("Приглашение уже использовано");
        if (invitation.ExpiresAt < DateTimeOffset.UtcNow) return Result<JoinedTenant>.BadRequest("Срок приглашения истёк");

        var key = Membership.KeyFor(invitation.TenantId, userId);
        if (await session.LoadAsync<Membership>(key) is not null)
            return Result<JoinedTenant>.Conflict("Вы уже состоите в этой организации");

        var tenant = await session.LoadAsync<Tenant>(invitation.TenantId);
        if (tenant is null) return Result<JoinedTenant>.NotFound("Организация не найдена");

        session.Store(new Membership(key, userId, invitation.TenantId, invitation.Role, user.DisplayName()));
        session.Store(invitation with { UsedBy = userId });
        await session.SaveChangesAsync();

        return Result<JoinedTenant>.Ok(new JoinedTenant(tenant.Id, tenant.Slug, tenant.Name, invitation.Role));
    }
}