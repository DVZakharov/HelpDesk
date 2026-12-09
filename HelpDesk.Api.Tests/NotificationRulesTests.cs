using HelpDesk.Api.Features.Comments;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Tickets;
using Xunit;

namespace HelpDesk.Api.Tests;

// Кому и что приходит в уведомления: чистая логика, без базы и HTTP
public class NotificationRulesTests
{
    private static Ticket NewTicket(string author = "client", string? assignee = "agent") =>
        new() { Id = Guid.NewGuid(), Subject = "Тема", AuthorId = author, AssigneeId = assignee };

    private static TicketComment Comment(Ticket t, string authorId, bool @internal) =>
        new(Guid.NewGuid(), t.Id, authorId, "Имя", "Текст", @internal, DateTimeOffset.UtcNow);

    private static string[] Users(IEnumerable<Notification> notes) => [.. notes.Select(n => n.UserId).Order()];

    [Fact]
    public void Public_comment_from_client_notifies_only_the_assignee()
    {
        var t = NewTicket();

        var notes = NotificationRules.ForComment(t, Comment(t, "client", @internal: false));

        Assert.Equal(["agent"], Users(notes));
        Assert.All(notes, n => Assert.Equal(NotificationTypes.Comment, n.Type));
    }

    [Fact]
    public void Public_comment_from_agent_notifies_the_author()
    {
        var t = NewTicket();

        var notes = NotificationRules.ForComment(t, Comment(t, "agent", @internal: false));

        Assert.Equal(["client"], Users(notes));
    }

    [Fact]
    public void Internal_note_never_notifies_the_ticket_author()
    {
        var t = NewTicket();

        var notes = NotificationRules.ForComment(t, Comment(t, "other-staff", @internal: true));

        Assert.Equal(["agent"], Users(notes));
        Assert.All(notes, n => Assert.Equal(NotificationTypes.InternalNote, n.Type));
    }

    [Fact]
    public void Actor_is_never_notified_about_own_action()
    {
        var t = NewTicket(author: "same", assignee: "same");

        Assert.Empty(NotificationRules.ForComment(t, Comment(t, "same", @internal: false)));
        Assert.Empty(NotificationRules.ForStatus(t, TicketStatus.Resolved, "same"));
        Assert.Empty(NotificationRules.ForAssigned(t, "same", "same"));
    }

    [Fact]
    public void Status_change_notifies_author_and_assignee_or_only_author()
    {
        var t = NewTicket();

        Assert.Equal(["agent", "client"], Users(NotificationRules.ForStatus(t, TicketStatus.Resolved, "admin")));
        Assert.Equal(["client"], Users(NotificationRules.ForStatus(t, TicketStatus.InProgress, "admin", authorOnly: true)));
    }

    [Fact]
    public void Unassigned_ticket_is_not_a_notification_recipient()
    {
        var t = NewTicket(assignee: null);

        var notes = NotificationRules.ForComment(t, Comment(t, "client", @internal: false));

        Assert.Empty(notes);
    }
}
