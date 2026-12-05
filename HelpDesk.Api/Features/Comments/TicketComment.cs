namespace HelpDesk.Api.Features.Comments;

public record TicketComment(
    Guid Id, Guid TicketId, string AuthorId, string AuthorName,
    string Text, bool Internal, DateTimeOffset CreatedAt);
