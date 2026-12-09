namespace HelpDesk.Api.Features.Tickets;

public record TicketResponse(
    Guid Id,
    string Subject,
    string Description,
    TicketStatus Status,
    TicketPriority Priority,
    string AuthorId,
    string AuthorName,
    string? AssigneeId,
    string? AssigneeName,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ResolvedAt)
{
    public static TicketResponse From(Ticket t) => new(
        t.Id, t.Subject, t.Description, t.Status, t.Priority,
        t.AuthorId, t.AuthorName, t.AssigneeId, t.AssigneeName,
        t.CreatedAt, t.UpdatedAt, t.ResolvedAt);
}
