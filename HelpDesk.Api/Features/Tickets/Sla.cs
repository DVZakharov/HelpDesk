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
    Missed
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

/// <summary>
/// Сроки считаются в календарном времени от создания тикета и зависят от текущего приоритета:
/// при смене приоритета сроки пересчитываются. Все правила в одном месте, состояния нигде не хранятся.
/// </summary>
public static class Sla
{
    private const double AtRiskShare = 0.25;

    public static SlaTarget For(TicketPriority priority) => priority switch
    {
        TicketPriority.Urgent => new SlaTarget(TimeSpan.FromHours(1), TimeSpan.FromHours(4)),
        TicketPriority.High => new SlaTarget(TimeSpan.FromHours(4), TimeSpan.FromHours(24)),
        TicketPriority.Normal => new SlaTarget(TimeSpan.FromHours(8), TimeSpan.FromHours(72)),
        _ => new SlaTarget(TimeSpan.FromHours(24), TimeSpan.FromDays(7)),
    };

    public static SlaStatus Evaluate(
        TicketStatus status, TicketPriority priority, DateTimeOffset createdAt,
        DateTimeOffset? firstResponseAt, DateTimeOffset? resolvedAt, DateTimeOffset now)
    {
        var target = For(priority);
        var responseDue = createdAt + target.FirstResponse;
        var resolutionDue = createdAt + target.Resolution;

        var finished = status is TicketStatus.Resolved or TicketStatus.Closed;

        var response = Judge(firstResponseAt, responseDue, createdAt, finished, now);
        var resolution = Judge(resolvedAt, resolutionDue, createdAt, status == TicketStatus.Closed, now);

        return new SlaStatus(responseDue, resolutionDue, response, resolution);
    }

    private static SlaState Judge(
        DateTimeOffset? doneAt, DateTimeOffset due, DateTimeOffset createdAt, bool abandoned, DateTimeOffset now)
    {
        if (doneAt is { } at) return at <= due ? SlaState.Met : SlaState.Missed;
        if (abandoned) return SlaState.None;
        if (now > due) return SlaState.Breached;

        var window = due - createdAt;
        return due - now <= window * AtRiskShare ? SlaState.AtRisk : SlaState.OnTrack;
    }
}
