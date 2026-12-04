using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Invitations;

public static class RevokeInvitationEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Отозвать приглашение (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [WolverineDelete("/api/invitations/{id}")]
    public static async Task<Result<PendingInvitation>> Delete(Guid id, HttpContext http, IDocumentSession session,
        CancellationToken ct)
    {
        var tenantId = Guid.Parse(http.TenantId());

        var invitation = await session.LoadAsync<Invitation>(id, ct);
        if (invitation is null || invitation.TenantId != tenantId)
            return Result<PendingInvitation>.NotFound("Приглашение не найдено");
        if (invitation.UsedBy is not null)
            return Result<PendingInvitation>.Conflict("Приглашение уже использовано");

        session.Delete(invitation);
        await session.SaveChangesAsync(ct);

        return Result<PendingInvitation>.Ok(
            new PendingInvitation(invitation.Id, invitation.Role, invitation.ExpiresAt));
    }
}