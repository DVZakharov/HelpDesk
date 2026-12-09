namespace HelpDesk.Api.Features.Notifications;

public record Notification(
    Guid Id, string UserId, string Type, string Title, Guid? TicketId, bool Read, DateTimeOffset CreatedAt);

public record NotificationList(List<Notification> Items, int Unread);

public static class NotificationTypes
{
    public const string TicketCreated = "ticket-created";
    public const string Assigned = "ticket-assigned";
    public const string Comment = "comment-added";
    public const string InternalNote = "internal-note";
    public const string StatusChanged = "status-changed";
    public const string RoleChanged = "role-changed";
}
