using HelpDesk.Api.Features.Tickets;

namespace HelpDesk.Api.Features.Dashboard;

public record TicketRow(
    Guid Id,
    string Subject,
    TicketStatus Status,
    TicketPriority Priority,
    string? AssigneeId,
    string? AssigneeName,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt,
    DateTimeOffset? FirstResponseAt,
    IReadOnlyList<SlaPause>? Pauses = null);

public record DashboardSummary(
    int Total,
    int Active,
    int Unassigned,
    int CreatedInPeriod,
    int ResolvedInPeriod,
    double? AvgResolutionHours,
    int WaitingForClient = 0);

public record CountItem(string Key, int Count);

public record AssigneeLoad(string? UserId, string Name, int Active, int ResolvedInPeriod);

public record DayPoint(string Date, int Created, int Resolved);

public record SlaSummary(
    int Breached,
    int AtRisk,
    double? FirstResponseMetPercent,
    double? ResolutionMetPercent,
    double? AvgFirstResponseHours);

public record OverdueTicket(
    Guid Id,
    string Subject,
    TicketPriority Priority,
    string? AssigneeName,
    string Kind,
    DateTimeOffset DueAt);

public record DashboardData(
    DashboardSummary Summary,
    List<CountItem> ByStatus,
    List<CountItem> ByPriority,
    List<AssigneeLoad> Workload,
    List<DayPoint> Daily,
    SlaSummary Sla,
    List<OverdueTicket> Overdue);