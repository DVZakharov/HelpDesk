using System.Text.Json;
using StackExchange.Redis;

namespace HelpDesk.Api.Features.Realtime;

public record MembershipSignal(Guid TenantId, string UserId, bool Removed);

// Смена роли или удаление участника должны отключить его от групп на том экземпляре API, где живут его соединения.
// Подписки хранятся в памяти каждого экземпляра, поэтому сигнал получают все: через Redis, если он настроен
// (несколько реплик), иначе применяется сразу (один экземпляр)
public class MembershipBroadcaster(TicketNotifier notifier, IServiceProvider services)
{
    public static readonly RedisChannel Channel = RedisChannel.Literal("helpdesk:membership");

    public async Task PublishAsync(Guid tenantId, string userId, bool removed, CancellationToken ct)
    {
        var redis = services.GetService<IConnectionMultiplexer>();
        if (redis is null)
        {
            await notifier.DropConnectionsAsync(tenantId, userId, removed, ct);
            return;
        }

        var payload = JsonSerializer.Serialize(new MembershipSignal(tenantId, userId, removed));
        await redis.GetSubscriber().PublishAsync(Channel, payload);
    }
}

// Слушает сигнал на каждом экземпляре и применяет его к локальным соединениям.
// Pub/sub в Redis не хранит сообщения: экземпляр, потерявший связь с Redis, сигнал пропустит
public class MembershipChangeListener(
    IConnectionMultiplexer redis, TicketNotifier notifier, ILogger<MembershipChangeListener> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var queue = await redis.GetSubscriber().SubscribeAsync(MembershipBroadcaster.Channel);
        queue.OnMessage(message => HandleAsync(message.Message.ToString(), stoppingToken));

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // остановка приложения
        }

        await queue.UnsubscribeAsync();
    }

    private async Task HandleAsync(string payload, CancellationToken ct)
    {
        var signal = JsonSerializer.Deserialize<MembershipSignal>(payload);
        if (signal is null) return;

        // Повторы нужны: от этого зависит, останется ли пользователь в группах со старыми правами
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await notifier.DropConnectionsAsync(signal.TenantId, signal.UserId, signal.Removed, ct);
                return;
            }
            catch (Exception e) when (attempt < 3 && e is not OperationCanceledException)
            {
                log.LogWarning(e, "Не удалось применить смену прав {UserId}, попытка {Attempt}", signal.UserId, attempt);
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct);
            }
            catch (Exception e)
            {
                log.LogError(e, "Смена прав {UserId} не применена к соединениям этого экземпляра", signal.UserId);
                return;
            }
        }
    }
}
