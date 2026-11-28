namespace HelpDesk.Api.Features.Tenants;

public record Tenant(Guid Id, string Slug, string Name, DateTimeOffset CreatedAt);

// Резервация slug: Id = slug, поэтому повторное создание с тем же slug падает на уникальности
public record TenantSlug(string Id, Guid TenantId);

public record Membership(string Id, string UserId, Guid TenantId, string Role, string DisplayName)
{
    public static string KeyFor(Guid tenantId, string userId) => $"{tenantId}:{userId}";
}

// Приглашение глобальное: принимается до появления членства
public record Invitation(Guid Id, Guid TenantId, string Role, string CreatedBy, DateTimeOffset ExpiresAt, string? UsedBy);
public static class Roles
{
    public const string Admin = "admin";
    public const string Agent = "agent";
    public const string Client = "client";
}