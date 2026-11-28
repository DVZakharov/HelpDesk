namespace Helpdesk.Api.Features.Tenants;

public record Tenant(string Id, string Name, DateTimeOffset CreatedAt);

public record Membership(string Id, string UserId, string TenantId, string Role);

public static class Roles
{
    public const string Admin = "admin";
    public const string Agent = "agent";
    public const string Client = "client";
}