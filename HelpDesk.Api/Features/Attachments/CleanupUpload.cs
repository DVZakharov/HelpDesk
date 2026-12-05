using Amazon.S3;
using Marten;

namespace HelpDesk.Api.Features.Attachments;

// Отложенное сообщение: если загрузку так и не подтвердили, убираем запись и файл
public record CleanupUpload(Guid TenantId, Guid TicketId, Guid AttachmentId);

public static class CleanupUploadHandler
{
    // Ссылка на загрузку живёт 15 минут; берём запас
    public static readonly TimeSpan Delay = TimeSpan.FromHours(1);

    public static async Task Handle(CleanupUpload msg, IDocumentStore store, AttachmentStorage storage, CancellationToken ct)
    {
        await using var session = store.LightweightSession(msg.TenantId.ToString());

        var attachment = await session.LoadAsync<Attachment>(msg.AttachmentId, ct);
        if (attachment is null || attachment.Uploaded) return;   // подтвердили или уже убрано

        try
        {
            await storage.DeleteAsync(AttachmentStorage.UploadKeyFor(msg.TenantId, msg.TicketId, msg.AttachmentId), ct);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // файла нет, это нормально
        }

        session.Delete(attachment);
        await session.SaveChangesAsync(ct);
    }
}
