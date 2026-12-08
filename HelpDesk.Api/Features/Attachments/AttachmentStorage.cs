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

public record UploadedObject(long Size, string ETag, byte[] Head);

public class AttachmentStorage(IAmazonS3 s3)
{
    public const string Bucket = "attachments";
    private const int HeadSize = 512;

    public static string KeyFor(Guid tenantId, Guid ticketId, Guid attachmentId) =>
        $"{tenantId}/{ticketId}/{attachmentId}";

    public static string UploadKeyFor(Guid tenantId, Guid ticketId, Guid attachmentId) =>
        $"uploads/{KeyFor(tenantId, ticketId, attachmentId)}";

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
            ContentType = contentType,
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
                ContentDisposition = $"attachment; filename*=UTF-8''{Uri.EscapeDataString(fileName)}"
            }
        });

    public async Task<UploadedObject?> InspectAsync(string key, CancellationToken ct)
    {
        try
        {
            var meta = await s3.GetObjectMetadataAsync(Bucket, key, ct);
            var size = meta.ContentLength;
            var head = Array.Empty<byte>();

            if (size > 0 && size <= AttachmentRules.MaxSize)
            {
                using var obj = await s3.GetObjectAsync(new GetObjectRequest
                {
                    BucketName = Bucket,
                    Key = key,
                    ByteRange = new ByteRange(0, Math.Min(size, HeadSize) - 1),
                    EtagToMatch = meta.ETag
                }, ct);

                var buffer = new byte[(int)Math.Min(size, HeadSize)];
                var read = 0;
                while (read < buffer.Length)
                {
                    var n = await obj.ResponseStream.ReadAsync(buffer.AsMemory(read), ct);
                    if (n == 0) break;
                    read += n;
                }
                head = buffer[..read];
            }

            return new UploadedObject(size, meta.ETag, head);
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task<bool> CopyCheckedAsync(string sourceKey, string targetKey, string etag, CancellationToken ct)
    {
        try
        {
            await s3.CopyObjectAsync(new CopyObjectRequest
            {
                SourceBucket = Bucket,
                SourceKey = sourceKey,
                DestinationBucket = Bucket,
                DestinationKey = targetKey,
                ETagToMatch = etag
            }, ct);
            return true;
        }
        catch (AmazonS3Exception e) when (e.StatusCode == System.Net.HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }

    public Task DeleteAsync(string key, CancellationToken ct) => s3.DeleteObjectAsync(Bucket, key, ct);
}
