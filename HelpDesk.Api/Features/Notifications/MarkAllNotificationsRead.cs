using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Notifications;

public static class MarkAllNotificationsReadEndpoint
{
    [Tags("Уведомления")]
    [EndpointSummary("Отметить все уведомления прочитанными")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/notifications/read-all")]
    public static async Task<Result<NotificationList>> Post(ClaimsPrincipal user, IDocumentSession session,
        CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;

        var unread = await session.Query<Notification>()
            .Where(n => n.UserId == me && n.Read == false)
            .Take(500)
            .ToListAsync(ct);

        foreach (var n in unread)
        {
            session.Store(n with { Read = true });
        }
        await session.SaveChangesAsync(ct);

        return Result<NotificationList>.Ok(new NotificationList([], 0));
    }
}