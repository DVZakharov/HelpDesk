using JasperFx.Events;

namespace HelpDesk.Api.Features.Tickets;

public enum TicketStatus { Open, InProgress, Resolved, Closed }
public enum TicketPriority { Low, Normal, High, Urgent }

// События (факты, которые уже произошли)
public record TicketCreated(string Subject, string Description, TicketPriority Priority, string AuthorId, string AuthorName);
public record TicketAssigned(string AgentId, string AgentName, string AssignedBy);
public record TicketStatusChanged(TicketStatus Status, string ChangedBy);
public record CommentAdded(Guid CommentId, string AuthorId, string AuthorName, string Text, bool Internal);
public record AttachmentAdded(Guid AttachmentId, string FileName, long Size, string UploadedBy);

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
    public string AuthorName { get; set; } = "";
    public string? AssigneeName { get; set; }

    // Когда тикет был решён (для статистики). Пусто, пока он не решён или если его открыли заново.
    public DateTimeOffset? ResolvedAt { get; set; }

    public void Apply(IEvent<TicketCreated> e)
    {
        Id = e.StreamId;
        Subject = e.Data.Subject;
        Description = e.Data.Description;
        Priority = e.Data.Priority;
        AuthorId = e.Data.AuthorId;
        AuthorName = e.Data.AuthorName;
        Status = TicketStatus.Open;
        CreatedAt = UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<TicketAssigned> e)
    {
        AssigneeId = e.Data.AgentId;
        AssigneeName = e.Data.AgentName;
        UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<TicketStatusChanged> e)
    {
        Status = e.Data.Status;
        UpdatedAt = e.Timestamp;

        // Время решения: первый переход в «Решён» или «Закрыт». При повторном открытии сбрасывается.
        ResolvedAt = Status is TicketStatus.Resolved or TicketStatus.Closed
            ? (ResolvedAt ?? e.Timestamp)
            : null;
    }

    public void Apply(IEvent<CommentAdded> e) => UpdatedAt = e.Timestamp;

    public void Apply(IEvent<AttachmentAdded> e) => UpdatedAt = e.Timestamp;
}