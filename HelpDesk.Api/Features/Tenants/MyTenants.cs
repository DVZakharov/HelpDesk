using System.Security.Claims;
using HelpDesk.Api.Common;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

public record MyTenant(string Id, string Name, string Role);

public static class MyTenantsEndpoint
{
    [Authorize]
    [WolverineGet("/api/tenants/mine")]
    public static async Task<Result<List<MyTenant>>> Get(ClaimsPrincipal user, IQuerySession session)
    {
        var userId = user.FindFirstValue("sub")!;

        var memberships = await session.Query<Membership>()
            .Where(m => m.UserId == userId)
            .ToListAsync();

        var tenants = await session.LoadManyAsync<Tenant>(memberships.Select(m => m.TenantId).ToArray());

        var result = memberships
            .Join(tenants, m => m.TenantId, t => t.Id, (m, t) => new MyTenant(t.Id, t.Name, m.Role))
            .ToList();

        return Result<List<MyTenant>>.Ok(result);
    }
}