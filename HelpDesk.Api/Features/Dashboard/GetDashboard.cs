using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tenants;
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
        int? days, int? utcOffsetMinutes, HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var period = Math.Clamp(days ?? 30, 7, 90);
        var offset = TimeSpan.FromMinutes(Math.Clamp(utcOffsetMinutes ?? 0, -840, 840));

        // Паузы SLA лежат внутри документа тикета, поэтому читаем тикеты целиком
        var tickets = await session.Query<Ticket>().ToListAsync(ct);

        var rows = tickets
            .Select(t => new TicketRow(
                t.Id, t.Subject, t.Status, t.Priority, t.AssigneeId, t.AssigneeName,
                t.CreatedAt, t.ResolvedAt, t.FirstResponseAt, t.Pauses))
            .ToList();

        var policy = await session.LoadSlaPolicyAsync(Guid.Parse(http.TenantId()), ct);

        return Result<DashboardData>.Ok(DashboardCalculator.Compute(rows, DateTimeOffset.UtcNow, period, offset, policy));
    }
}