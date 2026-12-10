using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Dashboard;

public static class GetDashboardEndpoint
{
    [Tags("Дашборд")]
    [EndpointSummary("Сводка по тикетам организации за период (только сотрудники)")]
    [Authorize(Policy = AuthPolicies.TenantStaff)]
    [WolverineGet("/api/dashboard")]
    public static async Task<Result<DashboardData>> Get(
        int? days, int? utcOffsetMinutes, IQuerySession session, CancellationToken ct)
    {
        var period = Math.Clamp(days ?? 30, 7, 90);
        var offset = TimeSpan.FromMinutes(Math.Clamp(utcOffsetMinutes ?? 0, -840, 840));

        var raw = await session.Query<Ticket>()
            .Select(t => new
            {
                t.Id, t.Subject, t.Status, t.Priority, t.AssigneeId, t.AssigneeName,
                t.CreatedAt, t.ResolvedAt, t.FirstResponseAt
            })
            .ToListAsync(ct);

        var rows = raw
            .Select(r => new TicketRow(
                r.Id, r.Subject, r.Status, r.Priority, r.AssigneeId, r.AssigneeName,
                r.CreatedAt, r.ResolvedAt, r.FirstResponseAt))
            .ToList();

        return Result<DashboardData>.Ok(DashboardCalculator.Compute(rows, DateTimeOffset.UtcNow, period, offset));
    }
}