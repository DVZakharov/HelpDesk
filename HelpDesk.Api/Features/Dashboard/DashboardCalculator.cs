using HelpDesk.Api.Features.Tickets;

namespace HelpDesk.Api.Features.Dashboard;

public static class DashboardCalculator
{
    public static DashboardData Compute(
        IReadOnlyCollection<TicketRow> rows, DateTimeOffset now, int days, TimeSpan utcOffset)
    {
        // Границы дней считаются в часовом поясе пользователя, а не в UTC
        var today = now.ToOffset(utcOffset).Date;
        var firstDay = today.AddDays(-(days - 1));
        var periodStart = new DateTimeOffset(firstDay, utcOffset);

        static bool IsActive(TicketRow r) => r.Status is TicketStatus.Open or TicketStatus.InProgress;
        bool IsResolvedInPeriod(TicketRow r) => r.ResolvedAt is { } at && at >= periodStart;

        var active = rows.Where(IsActive).ToList();
        var resolved = rows.Where(IsResolvedInPeriod).ToList();

        // Среднее время решения: от создания до первого решения, среди решённых за период
        double? avgHours = resolved.Count == 0
            ? null
            : Math.Round(resolved.Average(r => (r.ResolvedAt!.Value - r.CreatedAt).TotalHours), 1);

        var summary = new DashboardSummary(
            Total: rows.Count,
            Active: active.Count,
            Unassigned: active.Count(r => r.AssigneeId is null),
            CreatedInPeriod: rows.Count(r => r.CreatedAt >= periodStart),
            ResolvedInPeriod: resolved.Count,
            AvgResolutionHours: avgHours);

        var byStatus = Enum.GetValues<TicketStatus>()
            .Select(s => new CountItem(s.ToString(), rows.Count(r => r.Status == s)))
            .ToList();

        var byPriority = Enum.GetValues<TicketPriority>()
            .Select(p => new CountItem(p.ToString(), rows.Count(r => r.Priority == p)))
            .ToList();

        // Нагрузка: активные тикеты и решённые за период на каждом исполнителе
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

        // Динамика по дням (в часовом поясе пользователя)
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

        return new DashboardData(summary, byStatus, byPriority, workload, daily);
    }
}