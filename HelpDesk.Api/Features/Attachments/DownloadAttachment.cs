using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Attachments;

public record DownloadTarget(string Url, DateTimeOffset ExpiresAt);

public static class DownloadAttachmentEndpoint
{
    [Tags("Вложения")]
    [EndpointSummary("Ссылка на скачивание вложения (действует 5 минут)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/attachments/{attachmentId}/download")]
    public static async Task<Result<DownloadTarget>> Get(
        Guid ticketId, Guid attachmentId, ClaimsPrincipal user, HttpContext http,
        IQuerySession session, AttachmentStorage storage, CancellationToken ct)
    {
        var ticket = await session.LoadAsync<Ticket>(ticketId, ct);
        if (ticket is null || (!http.IsStaff() && ticket.AuthorId != user.FindFirstValue("sub")))
            return Result<DownloadTarget>.NotFound("Тикет не найден");

        var attachment = await session.LoadAsync<Attachment>(attachmentId, ct);
        if (attachment is null || attachment.TicketId != ticketId || !attachment.Uploaded)
            return Result<DownloadTarget>.NotFound("Вложение не найдено");

        var expires = DateTimeOffset.UtcNow.AddMinutes(5);
        var url = storage.PresignDownload(
            AttachmentStorage.KeyFor(Guid.Parse(http.TenantId()), ticketId, attachmentId),
            attachment.FileName, expires.UtcDateTime);

        return Result<DownloadTarget>.Ok(new DownloadTarget(url, expires));
    }
}