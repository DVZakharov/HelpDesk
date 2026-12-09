using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using JasperFx;
using Marten;
using Wolverine;

namespace HelpDesk.Api.Features.Tickets;

// Общая «концовка» команд над тикетом: уведомления, сообщения для realtime через outbox,
// сохранение с проверкой версии потока. Эндпоинт отвечает только за проверки и сами события
public static class TicketChangeExtensions
{
    public const string ConcurrencyMessage = "Тикет только что изменили. Обновите страницу и повторите действие";

    // Кладёт уведомления в сессию и ставит в outbox сообщение для рассылки (уйдёт после коммита).
    // filter: false нужен, когда получатели уже заведомо подходящие (например, выбраны по роли)
    public static async Task StageNotificationsAsync(
        this IDocumentSession session, IMessageBus bus, Guid tenantId, List<Notification> notes,
        CancellationToken ct, bool filter = true)
    {
        if (notes.Count == 0) return;

        if (filter)
        {
            notes = await NotificationRecipients.FilterAsync(session, tenantId, notes, ct);
        }

        session.StoreObjects(notes);
        await bus.PublishNotificationsAsync(tenantId, notes);
    }

    // Для команд, которые меняют существующий тикет (события уже добавлены в поток):
    // публикует TicketChanged, ставит уведомления, сохраняет и возвращает свежий тикет.
    // Конфликт версий превращается в 409
    public static async Task<Result<TicketResponse>> SaveTicketChangeAsync(
        this IDocumentSession session, IMessageBus bus, Guid tenantId, Guid ticketId,
        List<Notification> notes, CancellationToken ct)
    {
        await bus.PublishAsync(new TicketChanged(tenantId, ticketId));
        await session.StageNotificationsAsync(bus, tenantId, notes, ct);

        try
        {
            await session.SaveChangesAsync(ct);
        }
        catch (ConcurrencyException)
        {
            return Result<TicketResponse>.Conflict(ConcurrencyMessage);
        }

        var updated = (await session.LoadAsync<Ticket>(ticketId, ct))!;

        return Result<TicketResponse>.Ok(TicketResponse.From(updated));
    }
}
