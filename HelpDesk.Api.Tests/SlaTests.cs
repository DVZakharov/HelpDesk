using HelpDesk.Api.Features.Dashboard;
using HelpDesk.Api.Features.Tickets;
using Xunit;

namespace HelpDesk.Api.Tests;

public class SlaTests
{
    private static readonly DateTimeOffset Created = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static SlaStatus Evaluate(
        TicketStatus status, TimeSpan after, TicketPriority priority = TicketPriority.Normal,
        TimeSpan? responseAfter = null, TimeSpan? resolvedAfter = null) =>
        Sla.Evaluate(status, priority, Created,
            responseAfter is { } r ? Created + r : null,
            resolvedAfter is { } d ? Created + d : null,
            Created + after);

    [Theory]
    [InlineData(TicketPriority.Urgent, 1, 4)]
    [InlineData(TicketPriority.High, 4, 24)]
    [InlineData(TicketPriority.Normal, 8, 72)]
    [InlineData(TicketPriority.Low, 24, 168)]
    public void Due_dates_follow_priority(TicketPriority priority, int responseHours, int resolutionHours)
    {
        var status = Evaluate(TicketStatus.Open, TimeSpan.Zero, priority);

        Assert.Equal(Created.AddHours(responseHours), status.FirstResponseDueAt);
        Assert.Equal(Created.AddHours(resolutionHours), status.ResolutionDueAt);
    }

    [Fact]
    public void Fresh_ticket_is_on_track()
    {
        var status = Evaluate(TicketStatus.Open, TimeSpan.FromMinutes(10));

        Assert.Equal(SlaState.OnTrack, status.FirstResponse);
        Assert.Equal(SlaState.OnTrack, status.Resolution);
    }

    [Fact]
    public void Last_quarter_of_the_window_is_at_risk()
    {
        var status = Evaluate(TicketStatus.Open, TimeSpan.FromHours(6.5));

        Assert.Equal(SlaState.AtRisk, status.FirstResponse);
        Assert.Equal(SlaState.OnTrack, status.Resolution);
        Assert.True(status.IsAtRisk);
        Assert.False(status.IsBreached);
    }

    [Fact]
    public void Missing_response_is_breached_only_after_the_due_time()
    {
        Assert.Equal(SlaState.AtRisk, Evaluate(TicketStatus.Open, TimeSpan.FromHours(8)).FirstResponse);
        Assert.Equal(SlaState.Breached, Evaluate(TicketStatus.Open, TimeSpan.FromHours(8.01)).FirstResponse);
    }

    [Fact]
    public void Answered_ticket_is_judged_by_the_time_of_the_answer_not_by_now()
    {
        var onTime = Evaluate(TicketStatus.InProgress, TimeSpan.FromDays(2), responseAfter: TimeSpan.FromHours(3));
        var late = Evaluate(TicketStatus.InProgress, TimeSpan.FromDays(2), responseAfter: TimeSpan.FromHours(9));

        Assert.Equal(SlaState.Met, onTime.FirstResponse);
        Assert.Equal(SlaState.Missed, late.FirstResponse);
    }

    [Fact]
    public void Resolved_ticket_is_judged_by_resolution_time()
    {
        var met = Evaluate(TicketStatus.Resolved, TimeSpan.FromDays(10),
            responseAfter: TimeSpan.FromHours(1), resolvedAfter: TimeSpan.FromHours(70));
        var missed = Evaluate(TicketStatus.Closed, TimeSpan.FromDays(10),
            responseAfter: TimeSpan.FromHours(1), resolvedAfter: TimeSpan.FromHours(80));

        Assert.Equal(SlaState.Met, met.Resolution);
        Assert.Equal(SlaState.Missed, missed.Resolution);
    }

    [Fact]
    public void Ticket_closed_without_answer_or_resolution_has_no_sla()
    {
        var status = Evaluate(TicketStatus.Closed, TimeSpan.FromDays(30));

        Assert.Equal(SlaState.None, status.FirstResponse);
        Assert.Equal(SlaState.None, status.Resolution);
        Assert.False(status.IsBreached);
    }

    [Fact]
    public void Resolved_without_any_answer_does_not_breach_the_response_time_afterwards()
    {
        var status = Evaluate(TicketStatus.Resolved, TimeSpan.FromDays(30), resolvedAfter: TimeSpan.FromHours(1));

        Assert.Equal(SlaState.None, status.FirstResponse);
        Assert.Equal(SlaState.Met, status.Resolution);
    }

    [Fact]
    public void Raising_priority_tightens_the_deadline()
    {
        var normal = Evaluate(TicketStatus.Open, TimeSpan.FromHours(2), TicketPriority.Normal);
        var urgent = Evaluate(TicketStatus.Open, TimeSpan.FromHours(2), TicketPriority.Urgent);

        Assert.Equal(SlaState.OnTrack, normal.FirstResponse);
        Assert.Equal(SlaState.Breached, urgent.FirstResponse);
    }

    [Fact]
    public void Ticket_response_exposes_sla_fields()
    {
        var ticket = new Ticket
        {
            Id = Guid.NewGuid(), Status = TicketStatus.Open, Priority = TicketPriority.High, CreatedAt = Created,
        };

        var r = TicketResponse.From(ticket, Created.AddHours(5));

        Assert.Equal(Created.AddHours(4), r.FirstResponseDueAt);
        Assert.Equal(Created.AddHours(24), r.ResolutionDueAt);
        Assert.Equal(SlaState.Breached, r.FirstResponseSla);
        Assert.Equal(SlaState.OnTrack, r.ResolutionSla);
        Assert.Null(r.FirstResponseAt);
    }
}

public class DashboardSlaTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    private static TicketRow Row(
        string subject, TicketStatus status, TicketPriority priority, TimeSpan age,
        TimeSpan? firstResponseAfter = null, TimeSpan? resolvedAfter = null)
    {
        var created = Now - age;
        return new TicketRow(
            Guid.NewGuid(), subject, status, priority, null, null, created,
            resolvedAfter is { } d ? created + d : null,
            firstResponseAfter is { } r ? created + r : null);
    }

    private static DashboardData Compute(params TicketRow[] rows) =>
        DashboardCalculator.Compute(rows, Now, 30, TimeSpan.Zero);

    [Fact]
    public void Counts_only_active_tickets_as_breached_and_lists_the_most_overdue_first()
    {
        var data = Compute(
            Row("давно без ответа", TicketStatus.Open, TicketPriority.Normal, TimeSpan.FromDays(3)),
            Row("недавно без ответа", TicketStatus.Open, TicketPriority.Normal, TimeSpan.FromHours(9)),
            Row("свежий", TicketStatus.Open, TicketPriority.Normal, TimeSpan.FromHours(1)),
            Row("закрыт", TicketStatus.Closed, TicketPriority.Urgent, TimeSpan.FromDays(9)));

        Assert.Equal(2, data.Sla.Breached);
        Assert.Equal(["давно без ответа", "недавно без ответа"], data.Overdue.Select(o => o.Subject).ToArray());
        Assert.All(data.Overdue, o => Assert.Equal("FirstResponse", o.Kind));
    }

    [Fact]
    public void Answered_but_not_resolved_ticket_is_overdue_by_resolution()
    {
        var data = Compute(Row("отвечен, не решён", TicketStatus.InProgress, TicketPriority.High,
            TimeSpan.FromHours(30), firstResponseAfter: TimeSpan.FromHours(1)));

        var overdue = Assert.Single(data.Overdue);
        Assert.Equal("Resolution", overdue.Kind);
        Assert.Equal(1, data.Sla.Breached);
    }

    [Fact]
    public void At_risk_excludes_tickets_that_are_already_breached()
    {
        var data = Compute(
            Row("на грани", TicketStatus.Open, TicketPriority.Normal, TimeSpan.FromHours(7)),
            Row("просрочен", TicketStatus.Open, TicketPriority.Normal, TimeSpan.FromHours(20)));

        Assert.Equal(1, data.Sla.AtRisk);
        Assert.Equal(1, data.Sla.Breached);
    }

    [Fact]
    public void Compliance_is_computed_over_tickets_answered_and_resolved_in_the_period()
    {
        var data = Compute(
            Row("в срок", TicketStatus.Resolved, TicketPriority.Normal, TimeSpan.FromDays(2),
                firstResponseAfter: TimeSpan.FromHours(2), resolvedAfter: TimeSpan.FromHours(20)),
            Row("с опозданием", TicketStatus.Resolved, TicketPriority.Normal, TimeSpan.FromDays(6),
                firstResponseAfter: TimeSpan.FromHours(10), resolvedAfter: TimeSpan.FromHours(100)));

        Assert.Equal(50, data.Sla.FirstResponseMetPercent);
        Assert.Equal(50, data.Sla.ResolutionMetPercent);
        Assert.Equal(6, data.Sla.AvgFirstResponseHours);
    }

    [Fact]
    public void Empty_dashboard_has_no_sla_figures()
    {
        var data = Compute();

        Assert.Equal(0, data.Sla.Breached);
        Assert.Null(data.Sla.FirstResponseMetPercent);
        Assert.Null(data.Sla.ResolutionMetPercent);
        Assert.Null(data.Sla.AvgFirstResponseHours);
        Assert.Empty(data.Overdue);
    }
}
