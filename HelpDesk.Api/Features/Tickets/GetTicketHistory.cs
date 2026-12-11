using System.Security.Claims;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tickets;

public record HistoryItem(long Version, DateTimeOffset At, string Type, string? ActorId, string ActorName, string Text);

public static class GetTicketHistoryEndpoint
{
    private static readonly Dictionary<TicketPriority, string> PriorityNames = new()
    {
        [TicketPriority.Low] = "низкий",
        [TicketPriority.Normal] = "обычный",
        [TicketPriority.High] = "высокий",
        [TicketPriority.Urgent] = "срочный",
    };

    private static readonly Dictionary<TicketStatus, string> StatusNames = new()
    {
        [TicketStatus.Open] = "открыт",
        [TicketStatus.InProgress] = "в работе",
        [TicketStatus.Waiting] = "ожидает клиента",
        [TicketStatus.Resolved] = "решён",
        [TicketStatus.Closed] = "закрыт",
    };

    [Tags("Тикеты")]
    [EndpointSummary("История тикета (клиент не видит внутренние заметки)")]
    [Authorize(Policy = AuthPolicies.TenantMember)]
    [WolverineGet("/api/tickets/{ticketId}/history")]
    public static async Task<Result<List<HistoryItem>>> Get(Guid ticketId, ClaimsPrincipal user, HttpContext http, 
        IQuerySession session, CancellationToken ct)
    {
        var ticket = await session.LoadVisibleTicketAsync(ticketId, user, http, ct);
        if (ticket is null)
            return Result<List<HistoryItem>>.NotFound("Тикет не найден");

        var tenantId = Guid.Parse(http.TenantId());
        var members = await session.Query<Membership>()
            .Where(m => m.TenantId == tenantId)
            .ToListAsync(ct);
        
        var names = members.ToDictionary(m => m.UserId, m => m.DisplayName);
        string NameOf(string? id) =>
            id == SystemActor.Id ? SystemActor.Name
            : id is not null && names.TryGetValue(id, out var n) ? n : "—";

        var staff = http.IsStaff();
        var items = new List<HistoryItem>();

        foreach (var e in await session.Events.FetchStreamAsync(ticketId, token: ct))
        {
            HistoryItem? item = e.Data switch
            {
                TicketCreated created => new(e.Version, e.Timestamp, "created", created.AuthorId,
                    string.IsNullOrEmpty(created.AuthorName) ? NameOf(created.AuthorId) : created.AuthorName,
                    $"Тикет создан: {created.Subject}"),

                TicketAssigned assigned => new(e.Version, e.Timestamp, "assigned", assigned.AssignedBy,
                    NameOf(assigned.AssignedBy),
                    $"Назначен исполнитель: {(string.IsNullOrEmpty(assigned.AgentName) ? NameOf(assigned.AgentId) : assigned.AgentName)}"),

                TicketUnassigned unassigned => new(e.Version, e.Timestamp, "unassigned", unassigned.RemovedBy,
                    NameOf(unassigned.RemovedBy), "Исполнитель снят"),

                TicketStatusChanged changed => new(e.Version, e.Timestamp, "statusChanged", changed.ChangedBy,
                    NameOf(changed.ChangedBy), $"Статус изменён на «{StatusNames[changed.Status]}»"),

                TicketPriorityChanged priority => new(e.Version, e.Timestamp, "priorityChanged", priority.ChangedBy,
                    NameOf(priority.ChangedBy), $"Приоритет изменён на «{PriorityNames[priority.Priority]}»"),

                CommentAdded comment when !comment.Internal || staff => new(e.Version, e.Timestamp,
                    comment.Internal ? "internalNote" : "commentAdded", comment.AuthorId, comment.AuthorName,
                    comment.Internal ? "Внутренняя заметка" : "Комментарий"),

                AttachmentAdded file => new(e.Version, e.Timestamp, "attachmentAdded", file.UploadedBy,
                    NameOf(file.UploadedBy), $"Добавлен файл: {file.FileName}"),

                _ => null
            };

            if (item is not null) items.Add(item);
        }

        return Result<List<HistoryItem>>.Ok(items);
    }
}