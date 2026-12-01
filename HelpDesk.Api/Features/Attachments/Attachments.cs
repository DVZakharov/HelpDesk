using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public record Attachment(
    Guid Id, Guid TicketId, string FileName, string ContentType,
    long Size, string UploadedBy, bool Uploaded, DateTimeOffset CreatedAt);

public record RequestUpload(string FileName, string ContentType, long Size);
public record UploadTarget(Guid AttachmentId, string UploadUrl, DateTimeOffset ExpiresAt, string ContentType);
public record DownloadTarget(string Url, DateTimeOffset ExpiresAt);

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

// 1. Запросить ссылку для загрузки
public static class RequestUploadEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Запросить ссылку для загрузки файла (PUT по этой ссылке, затем complete)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/tickets/{ticketId}/attachments")]
    public static async Task<Result<UploadTarget>> Post(
        Guid ticketId, RequestUpload cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, AttachmentStorage storage)
    {
        var me = user.FindFirstValue("sub")!;
        var ticket = await session.LoadAsync<Ticket>(ticketId);

        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != me))
            return Result<UploadTarget>.NotFound("Тикет не найден");
        if (ticket.Status == TicketStatus.Closed)
            return Result<UploadTarget>.Conflict("Тикет закрыт, вложения недоступны");

        var attachment = new Attachment(
            Guid.CreateVersion7(), ticketId, Path.GetFileName(cmd.FileName.Trim()),
            cmd.ContentType, cmd.Size, me, false, DateTimeOffset.UtcNow);
        session.Store(attachment);
        await session.SaveChangesAsync();

        var tenantId = Guid.Parse(http.TenantId());
        var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        var url = storage.PresignUpload(
            AttachmentStorage.KeyFor(tenantId, ticketId, attachment.Id), cmd.ContentType, expires.UtcDateTime);

        return Result<UploadTarget>.Created(new UploadTarget(attachment.Id, url, expires, cmd.ContentType));
    }
}

// 2. Подтвердить загрузку: проверяем файл в хранилище
public static class CompleteUploadEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Подтвердить загрузку файла")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/tickets/{ticketId}/attachments/{attachmentId}/complete")]
    public static async Task<Result<Attachment>> Post(
        Guid ticketId, Guid attachmentId, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, AttachmentStorage storage, TicketNotifier notifier)
    {
        var me = user.FindFirstValue("sub")!;
        var attachment = await session.LoadAsync<Attachment>(attachmentId);

        if (attachment is null || attachment.TicketId != ticketId || attachment.UploadedBy != me)
            return Result<Attachment>.NotFound("Вложение не найдено");
        if (attachment.Uploaded)
            return Result<Attachment>.Ok(attachment);   // повторное подтверждение безопасно

        var tenantId = Guid.Parse(http.TenantId());
        var key = AttachmentStorage.KeyFor(tenantId, ticketId, attachmentId);

        var actualSize = await storage.GetSizeAsync(key);
        if (actualSize is null)
            return Result<Attachment>.BadRequest("Файл не загружен");

        if (actualSize > AttachmentRules.MaxSize)   // ссылка не ограничивает размер, проверяем тут
        {
            await storage.DeleteAsync(key);
            session.Delete(attachment);
            await session.SaveChangesAsync();
            return Result<Attachment>.BadRequest("Файл превышает 10 МБ и удалён");
        }

        var done = attachment with { Uploaded = true, Size = actualSize.Value };
        session.Store(done);
        session.Events.Append(ticketId, new AttachmentAdded(done.Id, done.FileName, done.Size, me));
        await session.SaveChangesAsync();

        await notifier.AttachmentAdded(tenantId, done);
        return Result<Attachment>.Ok(done);
    }
}

// 3. Список вложений тикета
public static class ListAttachmentsEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Вложения тикета")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/attachments")]
    public static async Task<Result<List<Attachment>>> Get(
        Guid ticketId, ClaimsPrincipal user, HttpContext http, IQuerySession session)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<List<Attachment>>.NotFound("Тикет не найден");

        var items = await session.Query<Attachment>()
            .Where(a => a.TicketId == ticketId && a.Uploaded)
            .OrderBy(a => a.CreatedAt)
            .ToListAsync();

        return Result<List<Attachment>>.Ok([.. items]);
    }
}

// 4. Ссылка на скачивание
public static class DownloadAttachmentEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Ссылка на скачивание вложения (действует 5 минут)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/attachments/{attachmentId}/download")]
    public static async Task<Result<DownloadTarget>> Get(
        Guid ticketId, Guid attachmentId, ClaimsPrincipal user, HttpContext http,
        IQuerySession session, AttachmentStorage storage)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<DownloadTarget>.NotFound("Тикет не найден");

        var attachment = await session.LoadAsync<Attachment>(attachmentId);
        if (attachment is null || attachment.TicketId != ticketId || !attachment.Uploaded)
            return Result<DownloadTarget>.NotFound("Вложение не найдено");

        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var url = storage.PresignDownload(
            AttachmentStorage.KeyFor(Guid.Parse(http.TenantId()), ticketId, attachmentId),
            attachment.FileName, expires.UtcDateTime);

        return Result<DownloadTarget>.Ok(new DownloadTarget(url, expires));
    }
}