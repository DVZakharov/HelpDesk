namespace HelpDesk.Api.Features.Tenants;

public record Tenant(Guid Id, string Slug, string Name, DateTimeOffset CreatedAt, string? CreatedBy = null);

public record TenantSlug(string Id, Guid TenantId);
