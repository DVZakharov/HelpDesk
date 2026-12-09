using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Marten.Patching;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

public record TenantWho(string TenantId, string Role);

public static class GetMyRoleEndpoint
{
    [Tags("Организации")]
    [EndpointSummary("Моя роль в организации (заодно подтягивает актуальное имя из токена)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tenant/whoami")]
    public static async Task<Result<TenantWho>> Get(
        HttpContext http, ClaimsPrincipal user, IDocumentSession session, CancellationToken ct)
    {
        // Имя в Membership записывается при вступлении и само не меняется. Клиент вызывает этот метод при входе
        // в организацию, поэтому здесь его и обновляем. Патчим только одно поле, а не перезаписываем документ целиком:
        // иначе гонка со сменой роли или удалением участника вернула бы старую роль или воскресила бы удалённого
        var tokenName = user.DisplayNameOrNull();
        var storedName = (string)http.Items[TenantAccess.DisplayNameKey]!;

        if (tokenName is not null && tokenName != storedName)
        {
            var key = Membership.KeyFor(Guid.Parse(http.TenantId()), user.FindFirstValue("sub")!);
            session.Patch<Membership>(key).Set(m => m.DisplayName, tokenName);
            await session.SaveChangesAsync(ct);
        }

        return Result<TenantWho>.Ok(new TenantWho(http.TenantId(), http.TenantRole()));
    }
}
