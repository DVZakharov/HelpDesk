namespace HelpDesk.Api.Features.Tickets;

public enum SlaState
{
    /// <summary>Срок не применим: тикет закрыт, не получив ответа или решения.</summary>
    None,
    OnTrack,
    /// <summary>Остаётся меньше четверти отведённого времени.</summary>
    AtRisk,
    /// <summary>Срок прошёл, а ответа или решения ещё нет.</summary>
    Breached,
    Met,
    /// <summary>Ответили или решили, но уже после срока.</summary>
    Missed,
    /// <summary>Тикет ждёт ответа клиента: часы остановлены.</summary>
    Paused
}

public record SlaTarget(TimeSpan FirstResponse, TimeSpan Resolution);

public record SlaStatus(
    DateTimeOffset FirstResponseDueAt,
    DateTimeOffset ResolutionDueAt,
    SlaState FirstResponse,
    SlaState Resolution)
{
    public bool IsBreached => FirstResponse == SlaState.Breached || Resolution == SlaState.Breached;
    public bool IsAtRisk => FirstResponse == SlaState.AtRisk || Resolution == SlaState.AtRisk;
}

/// <summary>Срок в часах для одного приоритета.</summary>
public record SlaRule(int FirstResponseHours, int ResolutionHours);

/// <summary>
/// Рабочее время организации. Дни по ISO: 1 = понедельник … 7 = воскресенье.
/// Начало и конец задаются минутами от полуночи по местному времени часового пояса организации.
/// </summary>
public record WorkingHours(bool Enabled, string TimeZone, int[] Days, int StartMinute, int EndMinute)
{
    public static WorkingHours Default => new(false, "UTC", [1, 2, 3, 4, 5], 9 * 60, 18 * 60);
}

/// <summary>Сроки по приоритетам и рабочее время. Без настроек организации действует <see cref="Default"/>.</summary>
public record SlaPolicy(SlaRule Urgent, SlaRule High, SlaRule Normal, SlaRule Low, WorkingHours Hours)
{
    public static SlaPolicy Default => new(
        new SlaRule(1, 4), new SlaRule(4, 24), new SlaRule(8, 72), new SlaRule(24, 168), WorkingHours.Default);

    public SlaRule For(TicketPriority priority) => priority switch
    {
        TicketPriority.Urgent => Urgent,
        TicketPriority.High => High,
        TicketPriority.Normal => Normal,
        _ => Low,
    };
}

/// <summary>Промежуток, в который часы SLA стояли: тикет ждал ответа клиента. Пока ожидание идёт, <paramref name="End"/> пуст.</summary>
public record SlaPause(DateTimeOffset Start, DateTimeOffset? End);

/// <summary>
/// Сроки считаются от создания тикета и зависят от текущего приоритета: при смене приоритета сроки пересчитываются.
/// Если в организации включено рабочее время, часы идут только внутри рабочих окон. Пока тикет ждёт клиента, часы
/// стоят, а срок сдвигается на время ожидания. Все правила в одном месте, состояния нигде не хранятся.
/// </summary>
public static class Sla
{
    private const double AtRiskShare = 0.25;

    private static readonly IReadOnlyList<SlaPause> NoPauses = [];

    public static SlaTarget For(TicketPriority priority) => For(SlaPolicy.Default, priority);

    public static SlaTarget For(SlaPolicy policy, TicketPriority priority)
    {
        var rule = policy.For(priority);
        return new SlaTarget(TimeSpan.FromHours(rule.FirstResponseHours), TimeSpan.FromHours(rule.ResolutionHours));
    }

    public static SlaStatus Evaluate(
        TicketStatus status, TicketPriority priority, DateTimeOffset createdAt,
        DateTimeOffset? firstResponseAt, DateTimeOffset? resolvedAt, DateTimeOffset now,
        SlaPolicy? policy = null, IReadOnlyList<SlaPause>? pauses = null)
    {
        policy ??= SlaPolicy.Default;
        pauses ??= NoPauses;

        var target = For(policy, priority);
        var clock = SlaClock.For(policy.Hours);

        var responseDue = DueAt(clock, createdAt, target.FirstResponse, pauses, now);
        var resolutionDue = DueAt(clock, createdAt, target.Resolution, pauses, now);

        var finished = status is TicketStatus.Resolved or TicketStatus.Closed;
        var paused = status == TicketStatus.Waiting;
        var counted = CountedTime(clock, createdAt, now, pauses);

        var response = Judge(firstResponseAt, responseDue, target.FirstResponse, counted, finished, paused, now);
        var resolution = Judge(resolvedAt, resolutionDue, target.Resolution, counted, status == TicketStatus.Closed, paused, now);

        return new SlaStatus(responseDue, resolutionDue, response, resolution);
    }

    /// <summary>
    /// Момент, когда истечёт срок, если не считать время ожидания клиента. Для идущего сейчас ожидания
    /// срок показывается так, как будто оно закончилось в этот миг.
    /// </summary>
    private static DateTimeOffset DueAt(
        SlaClock clock, DateTimeOffset createdAt, TimeSpan target, IReadOnlyList<SlaPause> pauses, DateTimeOffset now)
    {
        var cursor = createdAt;
        var left = target;

        foreach (var pause in pauses.OrderBy(p => p.Start))
        {
            var start = pause.Start > cursor ? pause.Start : cursor;
            var counted = clock.Between(cursor, start);
            if (counted >= left) return clock.Add(cursor, left);

            left -= counted;
            var end = pause.End ?? now;
            cursor = end > start ? end : start;
        }

        return clock.Add(cursor, left);
    }

    /// <summary>Сколько учитываемого времени прошло от создания до <paramref name="now"/> без пауз.</summary>
    private static TimeSpan CountedTime(
        SlaClock clock, DateTimeOffset createdAt, DateTimeOffset now, IReadOnlyList<SlaPause> pauses)
    {
        var cursor = createdAt;
        var total = TimeSpan.Zero;

        foreach (var pause in pauses.OrderBy(p => p.Start))
        {
            var start = pause.Start > cursor ? pause.Start : cursor;
            if (start >= now) break;

            total += clock.Between(cursor, start);
            var end = pause.End ?? now;
            cursor = end > start ? end : start;
            if (cursor >= now) return total;
        }

        return total + clock.Between(cursor, now);
    }

    private static SlaState Judge(
        DateTimeOffset? doneAt, DateTimeOffset due, TimeSpan target, TimeSpan counted,
        bool abandoned, bool paused, DateTimeOffset now)
    {
        if (doneAt is { } at) return at <= due ? SlaState.Met : SlaState.Missed;
        if (abandoned) return SlaState.None;
        if (paused) return SlaState.Paused;
        if (now > due) return SlaState.Breached;

        return target - counted <= target * AtRiskShare ? SlaState.AtRisk : SlaState.OnTrack;
    }
}
