using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Invitations;

public record PendingInvitation(Guid Id, string Role, DateTimeOffset ExpiresAt);

public static class ListInvitationsEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Действующие приглашения организации (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [WolverineGet("/api/invitations")]
    public static async Task<Result<List<PendingInvitation>>> Get(HttpContext http, IQuerySession session,
        CancellationToken ct)
    {
        var tenantId = Guid.Parse(http.TenantId());
        var now = DateTimeOffset.UtcNow;

        var items = await session.Query<Invitation>()
            .Where(i => i.TenantId == tenantId && i.UsedBy == null && i.ExpiresAt > now)
            .OrderBy(i => i.ExpiresAt)
            .ToListAsync(ct);

        return Result<List<PendingInvitation>>.Ok(
            [.. items.Select(i => new PendingInvitation(i.Id, i.Role, i.ExpiresAt))]);
    }
}