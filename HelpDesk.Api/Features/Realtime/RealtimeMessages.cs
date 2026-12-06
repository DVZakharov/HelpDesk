using HelpDesk.Api.Features.Notifications;
using Wolverine;

namespace HelpDesk.Api.Features.Realtime;

// Сообщения о том, что в базе уже изменилось. Эндпоинт публикует их через outbox Wolverine в той же транзакции,
// что и запись: если запись не прошла, сообщения нет; если прошла, оно будет доставлено даже после сбоя процесса.
// Данные в сообщениях только идентификаторы, обработчик читает актуальное состояние из базы сам

public record TicketChanged(Guid TenantId, Guid TicketId);

public record CommentPosted(Guid TenantId, Guid CommentId);

public record AttachmentUploaded(Guid TenantId, Guid AttachmentId);

public record NotificationsCreated(Guid TenantId, List<Guid> NotificationIds);

public record MembershipChanged(Guid TenantId, string UserId, bool Removed);

public static class RealtimeMessageExtensions
{
    // Ничего не публикует, если уведомлений нет
    public static ValueTask PublishNotificationsAsync(this IMessageBus bus, Guid tenantId, IReadOnlyCollection<Notification> notes) =>
        notes.Count == 0
            ? ValueTask.CompletedTask
            : bus.PublishAsync(new NotificationsCreated(tenantId, [.. notes.Select(n => n.Id)]));
}
