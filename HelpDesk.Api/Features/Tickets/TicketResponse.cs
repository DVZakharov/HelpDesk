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
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? FirstResponseAt,
    DateTimeOffset FirstResponseDueAt,
    DateTimeOffset ResolutionDueAt,
    SlaState FirstResponseSla,
    SlaState ResolutionSla)
{
    public static TicketResponse From(Ticket t) => From(t, DateTimeOffset.UtcNow);

    public static TicketResponse From(Ticket t, DateTimeOffset now)
    {
        var sla = Sla.Evaluate(t.Status, t.Priority, t.CreatedAt, t.FirstResponseAt, t.ResolvedAt, now);

        return new TicketResponse(
            t.Id, t.Subject, t.Description, t.Status, t.Priority,
            t.AuthorId, t.AuthorName, t.AssigneeId, t.AssigneeName,
            t.CreatedAt, t.UpdatedAt, t.ResolvedAt,
            t.FirstResponseAt, sla.FirstResponseDueAt, sla.ResolutionDueAt,
            sla.FirstResponse, sla.Resolution);
    }
}
