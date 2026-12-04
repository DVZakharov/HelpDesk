using Amazon.S3;
using Amazon.S3.Model;

namespace HelpDesk.Api.Features.Attachments;

public static class AttachmentRules
{
    public const long MaxSize = 10 * 1024 * 1024;   // 10 МБ

    public static readonly HashSet<string> AllowedTypes =
    [
        "image/png", "image/jpeg", "image/gif", "image/webp",
        "application/pdf", "text/plain"
    ];
}

// Тонкая обёртка над S3: ссылки на загрузку и скачивание, проверка размера, удаление
public class AttachmentStorage(IAmazonS3 s3)
{
    public const string Bucket = "attachments";

    public static string KeyFor(Guid tenantId, Guid ticketId, Guid attachmentId) =>
        $"{tenantId}/{ticketId}/{attachmentId}";

    private Protocol ProtocolForLinks() =>
        s3.Config.ServiceURL?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
            ? Protocol.HTTP : Protocol.HTTPS;

    public string PresignUpload(string key, string contentType, DateTime expiresUtc) =>
        s3.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = key,
            Verb = HttpVerb.PUT,
            Expires = expiresUtc,
            ContentType = contentType,   // клиент обязан отправить тот же Content-Type
            Protocol = ProtocolForLinks()
        });

    public string PresignDownload(string key, string fileName, DateTime expiresUtc) =>
        s3.GetPreSignedURL(new GetPreSignedUrlRequest
        {
            BucketName = Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = expiresUtc,
            Protocol = ProtocolForLinks(),
            ResponseHeaderOverrides = new ResponseHeaderOverrides
            {
                // filename* корректно передаёт кириллицу в имени файла
                ContentDisposition = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(fileName)}"
            }
        });

    // Размер реально загруженного файла, null если файла нет
    public async Task<long?> GetSizeAsync(string key, CancellationToken ct)
    {
        try
        {
            var meta = await s3.GetObjectMetadataAsync(Bucket, key, ct);
            return meta.ContentLength;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task DeleteAsync(string key, CancellationToken ct) => s3.DeleteObjectAsync(Bucket, key, ct);
}