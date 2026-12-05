using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Invitations;

public record JoinedTenant(Guid TenantId, string Slug, string Name, string Role);

public static class AcceptInvitationEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Принять приглашение (заголовок X-Tenant-Id не нужен)")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Create)]
    [WolverinePost("/api/invitations/{code}/accept")]
    public static async Task<Result<JoinedTenant>> Post(Guid code, ClaimsPrincipal user, IDocumentSession session, 
        CancellationToken ct)
    {
        var userId = user.FindFirstValue("sub")!;

        var invitation = await session.LoadAsync<Invitation>(code, ct);
        if (invitation is null) return Result<JoinedTenant>.NotFound("Приглашение не найдено");
        if (invitation.UsedBy is not null) return Result<JoinedTenant>.Conflict("Приглашение уже использовано");
        if (invitation.ExpiresAt < DateTimeOffset.UtcNow) return Result<JoinedTenant>.BadRequest("Срок приглашения истёк");

        var key = Membership.KeyFor(invitation.TenantId, userId);
        if (await session.LoadAsync<Membership>(key, ct) is not null)
            return Result<JoinedTenant>.Conflict("Вы уже состоите в этой организации");

        var tenant = await session.LoadAsync<Tenant>(invitation.TenantId, ct);
        if (tenant is null) return Result<JoinedTenant>.NotFound("Организация не найдена");

        // Занимаем приглашение: Id записи равен коду, поэтому второй одновременный приём упадёт на уникальности
        session.Insert(new InvitationUse(code, userId));
        session.Store(new Membership(key, userId, invitation.TenantId, invitation.Role, user.DisplayName()));
        session.Store(invitation with { UsedBy = userId });

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (DocumentAlreadyExistsException)
        {
            return Result<JoinedTenant>.Conflict("Приглашение уже использовано");
        }

        return Result<JoinedTenant>.Ok(new JoinedTenant(tenant.Id, tenant.Slug, tenant.Name, invitation.Role));
    }
}