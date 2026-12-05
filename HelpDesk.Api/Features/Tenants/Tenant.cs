namespace HelpDesk.Api.Features.Tenants;

public record Tenant(Guid Id, string Slug, string Name, DateTimeOffset CreatedAt);

// Резервация slug: Id = slug, поэтому повторное создание с тем же slug падает на уникальности
public record TenantSlug(string Id, Guid TenantId);
