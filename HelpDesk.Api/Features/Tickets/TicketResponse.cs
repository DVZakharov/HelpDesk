namespace HelpDesk.Api.Features.Tickets;

// Контракт API для тикета (ответы и payload SignalR). Агрегат Ticket наружу не отдаём:
// поле, добавленное в Ticket, не попадёт клиентам, пока его не добавят сюда осознанно.
// Набор полей совпадает с прежним JSON, поэтому клиенты не сломаются (порядок полей в JSON не важен)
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
