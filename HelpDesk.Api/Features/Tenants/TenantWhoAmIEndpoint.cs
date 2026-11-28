using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

public record TenantWho(string TenantId, string Role);

public static class TenantWhoAmIEndpoint
{
    [Tags("Организации")]
    [EndpointSummary("Моя роль в организации")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tenant/whoami")]
    public static Result<TenantWho> Get(HttpContext http) =>
        Result<TenantWho>.Ok(new TenantWho(
            http.Request.Headers[TenantAccess.Header].ToString(),
            (string)http.Items[TenantAccess.RoleKey]!));
}