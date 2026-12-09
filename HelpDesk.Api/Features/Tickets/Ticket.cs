using JasperFx.Events;

namespace HelpDesk.Api.Features.Tickets;

public enum TicketStatus { Open, InProgress, Resolved, Closed }
public enum TicketPriority { Low, Normal, High, Urgent }

// События (факты, которые уже произошли)
public record TicketCreated(string Subject, string Description, TicketPriority Priority, string AuthorId, string AuthorName);
public record TicketAssigned(string AgentId, string AgentName, string AssignedBy);
public record TicketUnassigned(string RemovedBy);
public record TicketStatusChanged(TicketStatus Status, string ChangedBy);
public record TicketPriorityChanged(TicketPriority Priority, string ChangedBy);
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

    // Закрытый тикет «заморожен»: ни комментариев, ни назначений, ни вложений
    // (методы, а не свойства: свойства попали бы в JSON документа и в ответы API)
    public bool CanComment() => Status != TicketStatus.Closed;
    public bool CanAssign() => Status != TicketStatus.Closed;
    public bool CanAttach() => Status != TicketStatus.Closed;
    public bool CanChangePriority() => Status != TicketStatus.Closed;

    public IReadOnlyList<TicketStatus> NextStatuses(bool isStaff) =>
        isStaff ? Transitions[Status] : CanMoveTo(TicketStatus.Closed) ? [TicketStatus.Closed] : [];

    public bool IsVisibleTo(string? userId, bool isStaff) => isStaff || (userId is not null && AuthorId == userId);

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

    public void Apply(IEvent<TicketUnassigned> e)
    {
        AssigneeId = null;
        AssigneeName = null;
        UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<TicketStatusChanged> e)
    {
        Status = e.Data.Status;
        UpdatedAt = e.Timestamp;

        switch (Status)
        {
            case TicketStatus.Resolved:
                ResolvedAt ??= e.Timestamp;
                break;
            case TicketStatus.Open or TicketStatus.InProgress:
                ResolvedAt = null;
                break;
        }
    }

    public void Apply(IEvent<TicketPriorityChanged> e)
    {
        Priority = e.Data.Priority;
        UpdatedAt = e.Timestamp;
    }

    public void Apply(IEvent<CommentAdded> e) => UpdatedAt = e.Timestamp;

    public void Apply(IEvent<AttachmentAdded> e) => UpdatedAt = e.Timestamp;
}