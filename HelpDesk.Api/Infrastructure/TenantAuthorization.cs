using HelpDesk.Api.Features.Tenants;
using Marten;
using Microsoft.AspNetCore.Authorization;

namespace HelpDesk.Api.Infrastructure;

public static class AuthPolicies
{
    public const string TenantMember = "tenant-member";   // любой участник организации
    public const string TenantStaff = "tenant-staff";     // агент или админ
    public const string TenantAdmin = "tenant-admin";     // только админ
}

public static class TenantAccess
{
    public const string Header = "X-Tenant-Id";
    public const string RoleKey = "tenant.role";
    public const string DisplayNameKey = "tenant.displayName";   // имя участника, как оно сохранено в организации
}

public class TenantRequirement(params string[] allowedRoles) : IAuthorizationRequirement
{
    public string[] AllowedRoles { get; } = allowedRoles;
}

public class TenantRequirementHandler(IHttpContextAccessor accessor, IQuerySession session)
    : AuthorizationHandler<TenantRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, TenantRequirement requirement)
    {
        var http = accessor.HttpContext;
        var userId = context.User.FindFirst("sub")?.Value;
        if (http is null || userId is null) return;

        var values = http.Request.Headers[TenantAccess.Header];
        if (values.Count != 1) return;
        var raw = values[0];

        if (!Guid.TryParse(raw, out var tenantId) || tenantId.ToString() != raw) return;

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId));
        if (membership is null || membership.TenantId != tenantId) return;

        if (requirement.AllowedRoles.Length > 0 && !requirement.AllowedRoles.Contains(membership.Role)) return;

        http.Items[TenantAccess.RoleKey] = membership.Role;
        http.Items[TenantAccess.DisplayNameKey] = membership.DisplayName;
        context.Succeed(requirement);
    }
}

public static class TenantAuthorizationExtensions
{
    public static IServiceCollection AddTenantAuthorization(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<IAuthorizationHandler, TenantRequirementHandler>();

        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.TenantMember, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement()))
            .AddPolicy(AuthPolicies.TenantStaff, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement(Roles.Agent, Roles.Admin)))
            .AddPolicy(AuthPolicies.TenantAdmin, p => p
                .RequireAuthenticatedUser()
                .AddRequirements(new TenantRequirement(Roles.Admin)));

        return services;
    }
}

public static class HttpContextTenantExtensions
{
    public static string TenantId(this HttpContext http) => http.Request.Headers[TenantAccess.Header].ToString();
    public static string TenantRole(this HttpContext http) => (string)http.Items[TenantAccess.RoleKey]!;
    public static bool IsStaff(this HttpContext http) => http.TenantRole() is Roles.Admin or Roles.Agent;
}

public static class ClaimsPrincipalExtensions
{
    // Имя из токена; null, если ни в одном из claim'ов его нет (пустые значения пропускаем)
    public static string? DisplayNameOrNull(this System.Security.Claims.ClaimsPrincipal user) =>
        new[] { "name", "preferred_username", "email" }
            .Select(claim => user.FindFirst(claim)?.Value)
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    public static string DisplayName(this System.Security.Claims.ClaimsPrincipal user) =>
        user.DisplayNameOrNull() ?? "unknown";
}