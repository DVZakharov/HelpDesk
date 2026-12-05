using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public record UploadTarget(Guid AttachmentId, string UploadUrl, DateTimeOffset ExpiresAt, string ContentType);
public record RequestUpload(string FileName, string ContentType, long Size);

public class RequestUploadValidator : AbstractValidator<RequestUpload>
{
    public RequestUploadValidator()
    {
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.ContentType)
            .Must(t => AttachmentRules.AllowedTypes.Contains(t))
            .WithMessage("Недопустимый тип файла (разрешены png, jpeg, gif, webp, pdf, txt)");
        RuleFor(x => x.Size)
            .InclusiveBetween(1, AttachmentRules.MaxSize)
            .WithMessage("Размер файла: от 1 байта до 10 МБ");
    }
}

public static class RequestUploadEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Запросить ссылку для загрузки файла (PUT по этой ссылке, затем complete)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [EnableRateLimiting(RateLimitPolicies.Create)]
    [WolverinePost("/api/tickets/{ticketId}/attachments")]
    public static async Task<Result<UploadTarget>> Post(
        Guid ticketId, RequestUpload cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, AttachmentStorage storage, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);

        if (ticket is null)
            return Result<UploadTarget>.NotFound("Тикет не найден");
        if (ticket.Status == TicketStatus.Closed)
            return Result<UploadTarget>.Conflict("Тикет закрыт, вложения недоступны");

        var attachment = new Attachment(
            Guid.CreateVersion7(), ticketId, Path.GetFileName(cmd.FileName.Trim()),
            cmd.ContentType, cmd.Size, me, false, DateTimeOffset.UtcNow);
        session.Store(attachment);
        await session.SaveChangesAsync(ct);

        var tenantId = Guid.Parse(http.TenantId());
        var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        var url = storage.PresignUpload(
            AttachmentStorage.UploadKeyFor(tenantId, ticketId, attachment.Id), cmd.ContentType, expires.UtcDateTime);

        // Если загрузку не подтвердят, запись и файл удалит обработчик (см. CleanupUploadHandler)
        await bus.ScheduleAsync(new CleanupUpload(tenantId, ticketId, attachment.Id), CleanupUploadHandler.Delay);

        return Result<UploadTarget>.Created(new UploadTarget(attachment.Id, url, expires, cmd.ContentType));
    }
}