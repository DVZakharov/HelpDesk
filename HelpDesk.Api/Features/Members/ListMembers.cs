using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Members;

public record MemberDto(string UserId, string DisplayName, string Role);

public static class ListMembersEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Участники организации")]
    [Authorize(Policy = AuthPolicies.TenantStaff)]
    [WolverineGet("/api/members")]
    public static async Task<Result<List<MemberDto>>> Get(HttpContext http, IQuerySession session,
        CancellationToken ct)
    {
        var tenantId = Guid.Parse(http.TenantId());

        var members = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId)
            .OrderBy(m => m.DisplayName)
            .ToListAsync(ct);

        return Result<List<MemberDto>>.Ok(
            members.Select(m => new MemberDto(m.UserId, m.DisplayName, m.Role)).ToList());
    }
}