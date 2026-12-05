namespace HelpDesk.Api.Features.Tenants;

public record Membership(string Id, string UserId, Guid TenantId, string Role, string DisplayName)
{
    public static string KeyFor(Guid tenantId, string userId) => $"{tenantId}:{userId}";
}
