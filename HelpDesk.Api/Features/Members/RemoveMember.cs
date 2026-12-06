using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Members;

public static class RemoveMemberEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Удалить участника из организации (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [WolverineDelete("/api/members/{userId}")]
    public static async Task<Result<MemberDto>> Delete(string userId, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var tenantId = Guid.Parse(http.TenantId());

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId), ct);
        if (membership is null || membership.TenantId != tenantId)
            return Result<MemberDto>.NotFound("Участник не найден");

        if (membership.Role == Roles.Admin && await MemberRules.IsLastAdminAsync(session, tenantId, userId, ct))
            return Result<MemberDto>.Conflict("Нельзя удалить единственного администратора");

        session.Delete(membership);
        await MemberRules.RevokeStaffAccessAsync(session, userId, user.FindFirstValue("sub")!, removed: true, ct);

        // Через outbox: после коммита пользователя отключат от всех групп организации
        await bus.PublishAsync(new MembershipChanged(tenantId, userId, Removed: true));

        await session.SaveChangesAsync(ct);

        if (await MemberRules.RestoreIfNoAdminAsync(session, tenantId, membership, ct))
            return Result<MemberDto>.Conflict("Нельзя удалить единственного администратора");

        return Result<MemberDto>.Ok(MemberRules.ToDto(membership));
    }
}