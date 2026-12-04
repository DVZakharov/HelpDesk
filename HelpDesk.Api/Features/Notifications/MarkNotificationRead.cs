using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Notifications;

public static class MarkNotificationReadEndpoint
{
    [Tags("Уведомления")]
    [EndpointSummary("Отметить уведомление прочитанным")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/notifications/{id}/read")]
    public static async Task<Result<Notification>> Post(Guid id, ClaimsPrincipal user, IDocumentSession session,
        CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var notification = await session.LoadAsync<Notification>(id, ct);

        // Чужое уведомление неотличимо от несуществующего
        if (notification is null || notification.UserId != me)
            return Result<Notification>.NotFound("Уведомление не найдено");

        if (!notification.Read)
        {
            notification = notification with { Read = true };
            session.Store(notification);
            await session.SaveChangesAsync(ct);
        }

        return Result<Notification>.Ok(notification);
    }
}