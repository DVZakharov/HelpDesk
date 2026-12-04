using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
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
        IDocumentSession session, AttachmentStorage storage, TicketNotifier notifier, CancellationToken ct)
    {
        var me = user.FindFirstValue("sub")!;
        var attachment = await session.LoadAsync<Attachment>(attachmentId, ct);

        if (attachment is null || attachment.TicketId != ticketId || attachment.UploadedBy != me)
            return Result<Attachment>.NotFound("Вложение не найдено");
        if (attachment.Uploaded)
            return Result<Attachment>.Ok(attachment);   // повторное подтверждение безопасно

        var tenantId = Guid.Parse(http.TenantId());
        var key = AttachmentStorage.KeyFor(tenantId, ticketId, attachmentId);

        var actualSize = await storage.GetSizeAsync(key, ct);
        if (actualSize is null)
            return Result<Attachment>.BadRequest("Файл не загружен");

        if (actualSize > AttachmentRules.MaxSize)   // ссылка не ограничивает размер, проверяем тут
        {
            await storage.DeleteAsync(key, ct);
            session.Delete(attachment);
            await session.SaveChangesAsync(ct);
            return Result<Attachment>.BadRequest("Файл превышает 10 МБ и удалён");
        }

        var done = attachment with { Uploaded = true, Size = actualSize.Value };
        session.Store(done);
        session.Events.Append(ticketId, new AttachmentAdded(done.Id, done.FileName, done.Size, me));
        await session.SaveChangesAsync(ct);

        await notifier.AttachmentAddedAsync(tenantId, done, ct);
        return Result<Attachment>.Ok(done);
    }
}