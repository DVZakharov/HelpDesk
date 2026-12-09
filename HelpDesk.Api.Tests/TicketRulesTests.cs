using HelpDesk.Api.Features.Tickets;
using Xunit;

namespace HelpDesk.Api.Tests;

// Чистые правила тикета: без Docker и без HTTP, выполняются мгновенно
public class TicketRulesTests
{
    [Theory]
    [InlineData(TicketStatus.Open, true)]
    [InlineData(TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Closed, false)]
    public void Closed_ticket_rejects_comments_assignment_and_attachments(TicketStatus status, bool allowed)
    {
        var ticket = new Ticket { Status = status };

        Assert.Equal(allowed, ticket.CanComment());
        Assert.Equal(allowed, ticket.CanAssign());
        Assert.Equal(allowed, ticket.CanAttach());
    }

    [Theory]
    [InlineData(TicketStatus.Open, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, false)]
    [InlineData(TicketStatus.InProgress, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Open, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, true)]
    [InlineData(TicketStatus.Closed, TicketStatus.Resolved, false)]
    public void Transitions_follow_the_table(TicketStatus from, TicketStatus to, bool allowed) =>
        Assert.Equal(allowed, new Ticket { Status = from }.CanMoveTo(to));

    [Theory]
    [InlineData(TicketStatus.Open)]
    [InlineData(TicketStatus.InProgress)]
    [InlineData(TicketStatus.Resolved)]
    public void Client_can_only_close_and_only_when_transition_exists(TicketStatus status) =>
        Assert.Equal(new[] { TicketStatus.Closed }, new Ticket { Status = status }.NextStatuses(isStaff: false));

    [Fact]
    public void Client_cannot_reopen_closed_ticket() =>
        Assert.Empty(new Ticket { Status = TicketStatus.Closed }.NextStatuses(isStaff: false));

    [Fact]
    public void Staff_can_reopen_closed_ticket() =>
        Assert.Equal(new[] { TicketStatus.Open }, new Ticket { Status = TicketStatus.Closed }.NextStatuses(isStaff: true));
}
