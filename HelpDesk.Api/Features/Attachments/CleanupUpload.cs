using Amazon.S3;
using Marten;

namespace HelpDesk.Api.Features.Attachments;

public record CleanupUpload(Guid TenantId, Guid TicketId, Guid AttachmentId);

public static class CleanupUploadHandler
{
    public static readonly TimeSpan Delay = TimeSpan.FromHours(1);

    public static async Task Handle(CleanupUpload msg, IDocumentStore store, AttachmentStorage storage, CancellationToken ct)
    {
        await using var session = store.LightweightSession(msg.TenantId.ToString());

        var attachment = await session.LoadAsync<Attachment>(msg.AttachmentId, ct);
        if (attachment is null || attachment.Uploaded) return;

        try
        {
            await storage.DeleteAsync(AttachmentStorage.UploadKeyFor(msg.TenantId, msg.TicketId, msg.AttachmentId), ct);
            // Если процесс упал после копирования, но до фиксации в БД, в финальном ключе остался файл-сирота.
            await storage.DeleteAsync(AttachmentStorage.KeyFor(msg.TenantId, msg.TicketId, msg.AttachmentId), ct);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
        }

        session.Delete(attachment);
        await session.SaveChangesAsync(ct);
    }
}
