using HelpDesk.Api.Features.Tickets;
using Marten;

namespace HelpDesk.Api.Features.Tenants;

public record Tenant(
    Guid Id, string Slug, string Name, DateTimeOffset CreatedAt, string? CreatedBy = null, SlaPolicy? Sla = null);

public record TenantSlug(string Id, Guid TenantId);

public static class TenantSlaExtensions
{
    /// <summary>Сроки и рабочее время организации; если их не настраивали, действуют значения по умолчанию.</summary>
    public static async Task<SlaPolicy> LoadSlaPolicyAsync(this IQuerySession session, Guid tenantId, CancellationToken ct) =>
        (await session.LoadAsync<Tenant>(tenantId, ct))?.Sla ?? SlaPolicy.Default;
}
