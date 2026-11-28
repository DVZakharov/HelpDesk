using JasperFx.Events;   // для IEvent<T>; если не найдёт, Rider предложит нужный using

namespace HelpDesk.Api.Features.Tickets;

public enum TicketStatus { Open, InProgress, Resolved, Closed }
public enum TicketPriority { Low, Normal, High, Urgent }

// События (факты, которые уже произошли)
public record TicketCreated(string Subject, string Description, TicketPriority Priority, string AuthorId);
public record TicketAssigned(string AgentId, string AssignedBy);
public record TicketStatusChanged(TicketStatus Status, string ChangedBy);

// Агрегат: текущее состояние тикета, собранное из событий
public class Ticket
{
    private static readonly Dictionary<TicketStatus, TicketStatus[]> Transitions = new()
    {
        [TicketStatus.Open] = [TicketStatus.InProgress, TicketStatus.Closed],
        [TicketStatus.InProgress] = [TicketStatus.Open, TicketStatus.Resolved, TicketStatus.Closed],
        [TicketStatus.Resolved] = [TicketStatus.InProgress, TicketStatus.Closed],
        [TicketStatus.Closed] = [TicketStatus.Open],
    };

    public bool CanMoveTo(TicketStatus next) => Transitions[Status].Contains(next);
    
    public Guid Id { get; set; }
    public string Subject { get; set; } = "";
    public string Description { get; set; } = "";
    public TicketStatus Status { get; set; }
    public TicketPriority Priority { get; set; }
    public string AuthorId { get; set; } = "";
    public string? AssigneeId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public void Apply(IEvent<TicketCreated> e)
    {
        Id = e.StreamId;
        Subject = e.Data.Subject;
        Description = e.Data.Description;
        Priority = e.Data.Priority;
        AuthorId = e.Data.AuthorId;
        Status = TicketStatus.Open;
        CreatedAt = UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<TicketAssigned> e)
    {
        AssigneeId = e.Data.AgentId;
        UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<TicketStatusChanged> e)
    {
        Status = e.Data.Status;
        UpdatedAt = e.Timestamp;
    }
}