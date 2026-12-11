using HelpDesk.Api.Features.Tickets;

namespace HelpDesk.Api.Features.Dashboard;

public static class DashboardCalculator
{
    public static DashboardData Compute(
        IReadOnlyCollection<TicketRow> rows, DateTimeOffset now, int days, TimeSpan utcOffset, SlaPolicy? policy = null)
    {
        var today = now.ToOffset(utcOffset).Date;
        var firstDay = today.AddDays(-(days - 1));
        var periodStart = new DateTimeOffset(firstDay, utcOffset);

        static bool IsActive(TicketRow r) => IsWorking(r.Status);
        bool IsResolvedInPeriod(TicketRow r) => r.ResolvedAt is { } at && at >= periodStart;

        var active = rows.Where(IsActive).ToList();
        var resolved = rows.Where(IsResolvedInPeriod).ToList();

        double? avgHours = resolved.Count == 0
            ? null
            : Math.Round(resolved.Average(r => (r.ResolvedAt!.Value - r.CreatedAt).TotalHours), 1);

        var summary = new DashboardSummary(
            Total: rows.Count,
            Active: active.Count,
            Unassigned: active.Count(r => r.AssigneeId is null),
            CreatedInPeriod: rows.Count(r => r.CreatedAt >= periodStart),
            ResolvedInPeriod: resolved.Count,
            AvgResolutionHours: avgHours,
            WaitingForClient: rows.Count(r => r.Status == TicketStatus.Waiting));

        var byStatus = Enum.GetValues<TicketStatus>()
            .Select(s => new CountItem(s.ToString(), rows.Count(r => r.Status == s)))
            .ToList();

        var byPriority = Enum.GetValues<TicketPriority>()
            .Select(p => new CountItem(p.ToString(), rows.Count(r => r.Priority == p)))
            .ToList();

        var workload = rows
            .Where(r => r.AssigneeId is not null)
            .GroupBy(r => r.AssigneeId!)
            .Select(g => new AssigneeLoad(
                g.Key,
                g.Select(r => r.AssigneeName).LastOrDefault(n => !string.IsNullOrEmpty(n)) ?? "—",
                g.Count(IsActive),
                g.Count(IsResolvedInPeriod)))
            .Where(w => w.Active > 0 || w.ResolvedInPeriod > 0)
            .OrderByDescending(w => w.Active)
            .ThenByDescending(w => w.ResolvedInPeriod)
            .ToList();

        var unassigned = summary.Unassigned;
        if (unassigned > 0)
        {
            workload.Insert(0, new AssigneeLoad(null, "Не назначено", unassigned, 0));
        }

        var createdByDay = rows
            .GroupBy(r => r.CreatedAt.ToOffset(utcOffset).Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var resolvedByDay = rows
            .Where(r => r.ResolvedAt.HasValue)
            .GroupBy(r => r.ResolvedAt!.Value.ToOffset(utcOffset).Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var daily = Enumerable.Range(0, days)
            .Select(i =>
            {
                var day = firstDay.AddDays(i);
                return new DayPoint(
                    day.ToString("yyyy-MM-dd"),
                    createdByDay.GetValueOrDefault(day),
                    resolvedByDay.GetValueOrDefault(day));
            })
            .ToList();

        var (sla, overdue) = ComputeSla(rows, now, periodStart, policy);

        return new DashboardData(summary, byStatus, byPriority, workload, daily, sla, overdue);
    }

    private const int OverdueLimit = 10;

    /// <summary>Тикет ещё в обработке: открыт, в работе или ждёт ответа клиента.</summary>
    private static bool IsWorking(TicketStatus s) => s is TicketStatus.Open or TicketStatus.InProgress or TicketStatus.Waiting;

    private static (SlaSummary, List<OverdueTicket>) ComputeSla(
        IReadOnlyCollection<TicketRow> rows, DateTimeOffset now, DateTimeOffset periodStart, SlaPolicy? policy)
    {
        var evaluated = rows
            .Select(r => (Row: r, Sla: Sla.Evaluate(r.Status, r.Priority, r.CreatedAt, r.FirstResponseAt, r.ResolvedAt, now, policy, r.Pauses)))
            .ToList();

        var active = evaluated.Where(e => IsWorking(e.Row.Status)).ToList();
        var breached = active.Where(e => e.Sla.IsBreached).ToList();
        var atRisk = active.Count(e => !e.Sla.IsBreached && e.Sla.IsAtRisk);

        var responded = evaluated
            .Where(e => e.Row.FirstResponseAt is { } at && at >= periodStart)
            .ToList();
        var resolved = evaluated
            .Where(e => e.Row.ResolvedAt is { } at && at >= periodStart)
            .ToList();

        double? avgFirstResponse = responded.Count == 0
            ? null
            : Math.Round(responded.Average(e => (e.Row.FirstResponseAt!.Value - e.Row.CreatedAt).TotalHours), 1);

        var summary = new SlaSummary(
            breached.Count,
            atRisk,
            MetPercent(responded.Select(e => e.Sla.FirstResponse)),
            MetPercent(resolved.Select(e => e.Sla.Resolution)),
            avgFirstResponse);

        var overdue = breached
            .Select(e =>
            {
                var responseDue = e.Sla.FirstResponse == SlaState.Breached ? e.Sla.FirstResponseDueAt : DateTimeOffset.MaxValue;
                var resolutionDue = e.Sla.Resolution == SlaState.Breached ? e.Sla.ResolutionDueAt : DateTimeOffset.MaxValue;
                var byResponse = responseDue <= resolutionDue;
                var kind = byResponse ? "FirstResponse" : "Resolution";
                var due = byResponse ? responseDue : resolutionDue;
                return new OverdueTicket(e.Row.Id, e.Row.Subject, e.Row.Priority, e.Row.AssigneeName, kind, due);
            })
            .OrderBy(o => o.DueAt)
            .Take(OverdueLimit)
            .ToList();

        return (summary, overdue);
    }

    private static double? MetPercent(IEnumerable<SlaState> states)
    {
        var judged = states.Where(s => s is SlaState.Met or SlaState.Missed).ToList();
        return judged.Count == 0
            ? null
            : Math.Round(100.0 * judged.Count(s => s == SlaState.Met) / judged.Count, 0);
    }
}