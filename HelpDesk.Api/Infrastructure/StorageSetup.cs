using Amazon.Runtime;
using Amazon.S3;
using HelpDesk.Api.Features.Attachments;

namespace HelpDesk.Api.Infrastructure;

public static class StorageSetup
{
    public static WebApplicationBuilder AddHelpDeskStorage(this WebApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString("rustfs")
                               ?? throw new InvalidOperationException("Нет строки подключения 'rustfs' (запускайте через AppHost)");

        var parts = connectionString
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2))      // значение может содержать '=', делим только по первому
            .Where(p => p.Length == 2)
            .ToDictionary(p => p[0].Trim(), p => p[1], StringComparer.OrdinalIgnoreCase);

        var s3 = new AmazonS3Client(
            new BasicAWSCredentials(parts["AccessKey"], parts["SecretKey"]),
            new AmazonS3Config
            {
                ServiceURL = parts["Endpoint"],
                ForcePathStyle = true,               // бакет в пути, а не в имени хоста (нужно для localhost)
                AuthenticationRegion = "us-east-1",
                // Новые версии SDK добавляют контрольные суммы, которые некоторые S3-совместимые
                // хранилища не принимают; просим их только там, где обязательно
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            });

        builder.Services.AddSingleton<IAmazonS3>(s3);
        builder.Services.AddSingleton<AttachmentStorage>();
        return builder;
    }
}