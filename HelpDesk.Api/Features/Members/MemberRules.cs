using HelpDesk.Api.Features.Tenants;
using Marten;

namespace HelpDesk.Api.Features.Members;

internal static class MemberRules
{
    public static MemberDto ToDto(Membership m) => new(m.UserId, m.DisplayName, m.Role);

    // В организации должен остаться хотя бы один администратор
    public static async Task<bool> IsLastAdminAsync(IQuerySession session, Guid tenantId, string userId, 
        CancellationToken ct)
    {
        var admins = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId && m.Role == Roles.Admin)
            .ToListAsync(ct);

        return admins.Count == 1 && admins[0].UserId == userId;
    }
}