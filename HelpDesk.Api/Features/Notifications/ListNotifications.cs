using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Notifications;

public static class ListNotificationsEndpoint
{
    [Tags("Уведомления")]
    [EndpointSummary("Мои уведомления в текущей организации")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/notifications")]
    public static async Task<Result<NotificationList>> Get(int? limit, ClaimsPrincipal user, IQuerySession session, 
        CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var take = Math.Clamp(limit ?? 30, 1, 100);

        var items = await session.Query<Notification>()
            .Where(n => n.UserId == me)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToListAsync(ct);

        var unread = await session.Query<Notification>()
            .Where(n => n.UserId == me && n.Read == false)
            .CountAsync(ct);

        return Result<NotificationList>.Ok(new NotificationList([.. items], unread));
    }
}