using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;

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

public static class NotificationRules
{
    private static readonly Dictionary<TicketStatus, string> StatusNames = new()
    {
        [TicketStatus.Open] = "открыт",
        [TicketStatus.InProgress] = "в работе",
        [TicketStatus.Resolved] = "решён",
        [TicketStatus.Closed] = "закрыт",
    };

    private static readonly Dictionary<string, string> RoleNames = new()
    {
        [Roles.Admin] = "администратор",
        [Roles.Agent] = "агент",
        [Roles.Client] = "клиент",
    };

    private static Notification Make(string userId, string type, string title, Guid? ticketId) =>
        new(Guid.CreateVersion7(), userId, type, title, ticketId, false, DateTimeOffset.UtcNow);

    private static IEnumerable<string> Recipients(string actorId, params string?[] ids) =>
        ids.Where(i => !string.IsNullOrEmpty(i) && i != actorId).Select(i => i!).Distinct();

    public static List<Notification> ForTicketCreated(
        Guid ticketId, string subject, string authorId, string authorName, IEnumerable<string> staffIds) =>
    [
        .. Recipients(authorId, [.. staffIds])
            .Select(u =>
                Make(u, NotificationTypes.TicketCreated, $"Новый тикет от {authorName}: «{subject}»", ticketId))
    ];

    public static List<Notification> ForAssigned(Ticket ticket, string assigneeId, string actorId) =>
    [
        .. Recipients(actorId, assigneeId)
            .Select(u => Make(u, NotificationTypes.Assigned, $"Вам назначен тикет «{ticket.Subject}»", ticket.Id))
    ];

    public static List<Notification> ForComment(Ticket ticket, TicketComment comment)
    {
        var recipients = comment.Internal
            ? Recipients(comment.AuthorId, ticket.AssigneeId)
            : Recipients(comment.AuthorId, ticket.AuthorId, ticket.AssigneeId);

        var type = comment.Internal ? NotificationTypes.InternalNote : NotificationTypes.Comment;
        var title = comment.Internal
            ? $"{comment.AuthorName}: внутренняя заметка в «{ticket.Subject}»"
            : $"{comment.AuthorName}: новое сообщение в «{ticket.Subject}»";

        return [.. recipients.Select(u => Make(u, type, title, ticket.Id))];
    }

    public static List<Notification> ForStatus(
        Ticket ticket, TicketStatus status, string actorId, bool authorOnly = false)
    {
        var recipients = authorOnly
            ? Recipients(actorId, ticket.AuthorId)
            : Recipients(actorId, ticket.AuthorId, ticket.AssigneeId);

        var title = $"Статус тикета «{ticket.Subject}»: {StatusNames[status]}";
        return recipients.Select(u => Make(u, NotificationTypes.StatusChanged, title, ticket.Id)).ToList();
    }

    public static List<Notification> ForRole(string userId, string role, string actorId) =>
    [
        .. Recipients(actorId, userId)
            .Select(u => Make(u, NotificationTypes.RoleChanged, $"Ваша роль в организации изменена: {RoleNames[role]}",
                null))
    ];
}