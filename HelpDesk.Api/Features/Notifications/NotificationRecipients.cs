using HelpDesk.Api.Features.Tenants;
using Marten;

namespace HelpDesk.Api.Features.Notifications;

// Уведомления получают только нынешние участники организации; про внутренние заметки узнаёт только персонал.
// Так уведомление не уходит удалённому или переведённому в клиенты человеку
public static class NotificationRecipients
{
    private static readonly HashSet<string> StaffOnly = [NotificationTypes.InternalNote, NotificationTypes.TicketCreated];

    public static async Task<List<Notification>> FilterAsync(
        IQuerySession session, Guid tenantId, List<Notification> notes, CancellationToken ct)
    {
        if (notes.Count == 0) return notes;

        var userIds = notes.Select(n => n.UserId).Distinct().ToList();
        var members = await session.LoadManyAsync<Membership>(
            ct, userIds.Select(u => Membership.KeyFor(tenantId, u)));

        var roles = members
            .Where(m => m.TenantId == tenantId)
            .ToDictionary(m => m.UserId, m => m.Role);

        return
        [
            .. notes.Where(n =>
                roles.TryGetValue(n.UserId, out var role)
                && (role is Roles.Admin or Roles.Agent || !StaffOnly.Contains(n.Type)))
        ];
    }
}
