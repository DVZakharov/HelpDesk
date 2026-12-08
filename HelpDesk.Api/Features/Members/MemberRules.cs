using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;
using Marten;

namespace HelpDesk.Api.Features.Members;

internal static class MemberRules
{
    public static MemberDto ToDto(Membership m) => new(m.UserId, m.DisplayName, m.Role);

    public static async Task<bool> IsLastAdminAsync(IQuerySession session, Guid tenantId, string userId, 
        CancellationToken ct)
    {
        var admins = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId && m.Role == Roles.Admin)
            .ToListAsync(ct);

        return admins.Count == 1 && admins[0].UserId == userId;
    }

    public static async Task<bool> RestoreIfNoAdminAsync(IDocumentSession session, Guid tenantId, Membership original,
        CancellationToken ct)
    {
        if (original.Role != Roles.Admin) return false;

        var admins = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId && m.Role == Roles.Admin)
            .CountAsync(ct);
        if (admins > 0) return false;

        session.Store(original);
        await session.SaveChangesAsync(ct);
        return true;
    }

    public static async Task RevokeStaffAccessAsync(IDocumentSession session, string userId, string actorId,
        bool removed, CancellationToken ct)
    {
        var assigned = await session.Query<Ticket>()
            .Where(t => t.AssigneeId == userId)
            .Select(t => t.Id)
            .ToListAsync(ct);

        foreach (var ticketId in assigned)
        {
            session.Events.Append(ticketId, new TicketUnassigned(actorId));
        }

        if (removed)
        {
            session.DeleteWhere<Notification>(n => n.UserId == userId);
        }
        else
        {
            session.DeleteWhere<Notification>(n => n.UserId == userId && n.Type != NotificationTypes.RoleChanged);
        }
    }
}
