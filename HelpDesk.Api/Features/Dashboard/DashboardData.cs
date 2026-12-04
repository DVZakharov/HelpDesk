using HelpDesk.Api.Features.Tickets;

namespace HelpDesk.Api.Features.Dashboard;

public record TicketRow(
    TicketStatus Status,
    TicketPriority Priority,
    string? AssigneeId,
    string? AssigneeName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

public record DashboardSummary(
    int Total,
    int Active,
    int Unassigned,
    int CreatedInPeriod,
    int ResolvedInPeriod,
    double? AvgResolutionHours);

public record CountItem(string Key, int Count);

public record AssigneeLoad(string? UserId, string Name, int Active, int ResolvedInPeriod);

public record DayPoint(string Date, int Created, int Resolved);

public record DashboardData(
    DashboardSummary Summary,
    List<CountItem> ByStatus,
    List<CountItem> ByPriority,
    List<AssigneeLoad> Workload,
    List<DayPoint> Daily);