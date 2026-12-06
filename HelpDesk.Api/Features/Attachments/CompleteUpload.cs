using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public static class CompleteUploadEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Подтвердить загрузку файла")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverinePost("/api/tickets/{ticketId}/attachments/{attachmentId}/complete")]
    public static async Task<Result<Attachment>> Post(
        Guid ticketId, Guid attachmentId, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, AttachmentStorage storage, IMessageBus bus, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var attachment = await session.LoadAsync<Attachment>(attachmentId, ct);

        if (attachment is null || attachment.TicketId != ticketId || attachment.UploadedBy != me)
            return Result<Attachment>.NotFound("Вложение не найдено");
        if (attachment.Uploaded)
            return Result<Attachment>.Ok(attachment);   // повторное подтверждение безопасно

        var tenantId = Guid.Parse(http.TenantId());
        var uploadKey = AttachmentStorage.UploadKeyFor(tenantId, ticketId, attachmentId);

        var file = await storage.InspectAsync(uploadKey, ct);
        if (file is null)
            return Result<Attachment>.BadRequest("Файл не загружен");

        // Ссылка на загрузку не ограничивает размер и содержимое, поэтому проверяем здесь
        if (file.Size > AttachmentRules.MaxSize)
            return await RejectAsync(attachment, uploadKey, "Файл превышает 10 МБ и удалён");
        if (!AttachmentSignature.Matches(attachment.ContentType, file.Head))
            return await RejectAsync(attachment, uploadKey, "Содержимое файла не соответствует заявленному типу, файл удалён");

        // Проверенный файл копируется в ключ, ссылки на который у клиента нет: старой ссылкой его уже не заменить.
        // Копируется именно проверенная версия (по ETag), поэтому подмена во время проверки не пройдёт
        var finalKey = AttachmentStorage.KeyFor(tenantId, ticketId, attachmentId);
        if (!await storage.CopyCheckedAsync(uploadKey, finalKey, file.ETag, ct))
            return await RejectAsync(attachment, uploadKey, "Файл изменили во время проверки, загрузите его заново");
        await storage.DeleteAsync(uploadKey, ct);

        var done = attachment with { Uploaded = true, Size = file.Size };
        session.Store(done);
        session.Events.Append(ticketId, new AttachmentAdded(done.Id, done.FileName, done.Size, me));
        await bus.PublishAsync(new AttachmentUploaded(tenantId, done.Id));   // через outbox, после коммита
        await session.SaveChangesAsync(ct);

        return Result<Attachment>.Ok(done);

        async Task<Result<Attachment>> RejectAsync(Attachment rejected, string key, string message)
        {
            await storage.DeleteAsync(key, ct);
            session.Delete(rejected);
            await session.SaveChangesAsync(ct);
            return Result<Attachment>.BadRequest(message);
        }
    }
}