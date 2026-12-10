using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public record AttachmentCompletion(Guid Id);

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
            return Result<Attachment>.Ok(attachment);

        var tenantId = Guid.Parse(http.TenantId());
        var uploadKey = AttachmentStorage.UploadKeyFor(tenantId, ticketId, attachmentId);

        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);
        if (ticket is null)
            return Result<Attachment>.NotFound("Тикет не найден");
        if (!ticket.CanAttach())
            return await RejectAsync(attachment, uploadKey, "Тикет закрыт, файл удалён", conflict: true);

        var file = await storage.InspectAsync(uploadKey, ct);
        if (file is null)
            return Result<Attachment>.BadRequest("Файл не загружен");

        if (file.Size > AttachmentRules.MaxSize)
            return await RejectAsync(attachment, uploadKey, "Файл превышает 10 МБ и удалён");
        if (!AttachmentSignature.Matches(attachment.ContentType, file.Head))
            return await RejectAsync(attachment, uploadKey, "Содержимое файла не соответствует заявленному типу, файл удалён");

        var finalKey = AttachmentStorage.KeyFor(tenantId, ticketId, attachmentId);
        if (!await storage.CopyCheckedAsync(uploadKey, finalKey, file.ETag, ct))
            return await RejectAsync(attachment, uploadKey, "Файл изменили во время проверки, загрузите его заново");
        await storage.DeleteAsync(uploadKey, ct);

        var done = attachment with { Uploaded = true, Size = file.Size };
        session.Store(done);
        // Страж от двойного завершения: второй параллельный запрос упадёт на дубле ключа,
        // и событие AttachmentAdded не будет записано повторно.
        session.Insert(new AttachmentCompletion(attachmentId));
        session.Events.Append(ticketId, new AttachmentAdded(done.Id, done.FileName, done.Size, me));
        await bus.PublishAsync(new AttachmentUploaded(tenantId, done.Id));

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (DocumentAlreadyExistsException)
        {
            return Result<Attachment>.Ok(done);
        }

        return Result<Attachment>.Ok(done);

        async Task<Result<Attachment>> RejectAsync(Attachment rejected, string key, string message, bool conflict = false)
        {
            await storage.DeleteAsync(key, ct);
            session.Delete(rejected);
            await session.SaveChangesAsync(ct);
            return conflict ? Result<Attachment>.Conflict(message) : Result<Attachment>.BadRequest(message);
        }
    }
}