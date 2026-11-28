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
    public const string RoleKey = "tenant.role";   // роль пользователя кладём в HttpContext.Items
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

        // Ровно одно непустое значение заголовка: это тот же заголовок, по которому
        // Wolverine выберет тенанта для сессии Marten, поэтому двусмысленности быть не должно
        var values = http.Request.Headers[TenantAccess.Header];
        if (values.Count != 1) return;
        var raw = values[0];

        // Только канонический GUID (нижний регистр, с дефисами): иначе один тенант
        // мог бы получиться в нескольких написаниях, и данные разъехались бы по разным тенантам Marten
        if (!Guid.TryParse(raw, out var tenantId) || tenantId.ToString() != raw) return;

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId));
        if (membership is null || membership.TenantId != tenantId) return;

        if (requirement.AllowedRoles.Length > 0 && !requirement.AllowedRoles.Contains(membership.Role)) return;

        http.Items[TenantAccess.RoleKey] = membership.Role;
        context.Succeed(requirement);   // без Succeed доступ будет отказан (403)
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
    public static string DisplayName(this System.Security.Claims.ClaimsPrincipal user) =>
        user.FindFirst("name")?.Value
        ?? user.FindFirst("preferred_username")?.Value
        ?? user.FindFirst("email")?.Value
        ?? "unknown";
}