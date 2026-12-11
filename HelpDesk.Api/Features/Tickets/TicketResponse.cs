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
    SlaState ResolutionSla,
    DateTimeOffset? WaitingSince = null)
{
    public static TicketResponse From(Ticket t, SlaPolicy? policy = null) => From(t, DateTimeOffset.UtcNow, policy);

    public static TicketResponse From(Ticket t, DateTimeOffset now, SlaPolicy? policy = null)
    {
        var sla = Sla.Evaluate(t.Status, t.Priority, t.CreatedAt, t.FirstResponseAt, t.ResolvedAt, now, policy, t.Pauses);

        return new TicketResponse(
            t.Id, t.Subject, t.Description, t.Status, t.Priority,
            t.AuthorId, t.AuthorName, t.AssigneeId, t.AssigneeName,
            t.CreatedAt, t.UpdatedAt, t.ResolvedAt,
            t.FirstResponseAt, sla.FirstResponseDueAt, sla.ResolutionDueAt,
            sla.FirstResponse, sla.Resolution, t.WaitingSince);
    }
}
