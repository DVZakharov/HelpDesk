using HelpDesk.Api.Features.Tickets;
using Xunit;

namespace HelpDesk.Api.Tests;

public class TicketResponseTests
{
    [Fact]
    public void Exposes_exactly_the_agreed_fields()
    {
        var actual = typeof(TicketResponse).GetProperties().Select(p => p.Name).Order().ToArray();
        var expected = new[]
        {
            "AssigneeId", "AssigneeName", "AuthorId", "AuthorName", "CreatedAt", "Description",
            "FirstResponseAt", "FirstResponseDueAt", "FirstResponseSla",
            "Id", "Priority", "ResolutionDueAt", "ResolutionSla", "ResolvedAt", "Status", "Subject", "UpdatedAt", "WaitingSince",
        };

        Assert.Equal(expected.Order().ToArray(), actual);
    }

    [Fact]
    public void Maps_every_field_from_ticket()
    {
        var created = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var updated = created.AddHours(1);
        var resolved = created.AddHours(2);
        var ticket = new Ticket
        {
            Id = Guid.NewGuid(), Subject = "s", Description = "d",
            Status = TicketStatus.Resolved, Priority = TicketPriority.High,
            AuthorId = "a1", AuthorName = "Автор", AssigneeId = "g1", AssigneeName = "Агент",
            CreatedAt = created, UpdatedAt = updated, ResolvedAt = resolved,
        };

        var r = TicketResponse.From(ticket);

        Assert.Equal(ticket.Id, r.Id);
        Assert.Equal("s", r.Subject);
        Assert.Equal("d", r.Description);
        Assert.Equal(TicketStatus.Resolved, r.Status);
        Assert.Equal(TicketPriority.High, r.Priority);
        Assert.Equal("a1", r.AuthorId);
        Assert.Equal("Автор", r.AuthorName);
        Assert.Equal("g1", r.AssigneeId);
        Assert.Equal("Агент", r.AssigneeName);
        Assert.Equal(created, r.CreatedAt);
        Assert.Equal(updated, r.UpdatedAt);
        Assert.Equal(resolved, r.ResolvedAt);
    }

    [Fact]
    public void Every_ticket_property_is_exposed_or_explicitly_hidden()
    {
        // Pauses — внутренний учёт для расчёта SLA: клиенту уходят только готовые сроки и WaitingSince
        var hidden = new[] { "Pauses" };
        var exposed = typeof(TicketResponse).GetProperties().Select(p => p.Name).ToHashSet();

        var missing = typeof(Ticket).GetProperties()
            .Select(p => p.Name)
            .Where(n => !exposed.Contains(n) && !hidden.Contains(n))
            .ToArray();

        Assert.Empty(missing);
    }
}
