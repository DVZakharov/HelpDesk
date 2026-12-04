namespace HelpDesk.Api.Features.Attachments;

public record Attachment(
    Guid Id, Guid TicketId, string FileName, string ContentType,
    long Size, string UploadedBy, bool Uploaded, DateTimeOffset CreatedAt);