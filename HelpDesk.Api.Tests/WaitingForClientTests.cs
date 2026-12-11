using System.Net;
using HelpDesk.Api.Features.Tickets;
using Xunit;

namespace HelpDesk.Api.Tests;

public class WaitingStatusRulesTests
{
    [Theory]
    [InlineData(TicketStatus.InProgress, TicketStatus.Waiting, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Waiting, false)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Waiting, false)]
    [InlineData(TicketStatus.Waiting, TicketStatus.InProgress, true)]
    [InlineData(TicketStatus.Waiting, TicketStatus.Resolved, true)]
    [InlineData(TicketStatus.Waiting, TicketStatus.Closed, true)]
    [InlineData(TicketStatus.Waiting, TicketStatus.Open, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Waiting, false)]
    public void Waiting_transitions_follow_the_table(TicketStatus from, TicketStatus to, bool allowed) =>
        Assert.Equal(allowed, new Ticket { Status = from }.CanMoveTo(to));

    [Fact]
    public void Client_can_close_a_ticket_that_waits_for_them() =>
        Assert.Equal(new[] { TicketStatus.Closed }, new Ticket { Status = TicketStatus.Waiting }.NextStatuses(isStaff: false));

    [Fact]
    public void Comments_are_still_allowed_while_waiting() =>
        Assert.True(new Ticket { Status = TicketStatus.Waiting }.CanComment());
}

public class SlaPauseTests
{
    private static readonly DateTimeOffset Created = new(2026, 3, 2, 9, 0, 0, TimeSpan.Zero);

    private static SlaStatus Evaluate(TicketStatus status, TimeSpan after, params SlaPause[] pauses) =>
        Sla.Evaluate(status, TicketPriority.Normal, Created, null, null, Created + after, null, pauses);

    private static SlaPause Pause(double fromHours, double? toHours = null) =>
        new(Created.AddHours(fromHours), toHours is { } t ? Created.AddHours(t) : null);

    [Fact]
    public void Finished_pause_shifts_the_due_date()
    {
        // Нормальный приоритет: 8 часов на ответ. Ожидание с 2-го по 30-й час сдвигает срок на 28 часов.
        var sla = Evaluate(TicketStatus.InProgress, TimeSpan.FromHours(31), Pause(2, 30));

        Assert.Equal(Created.AddHours(36), sla.FirstResponseDueAt);
        Assert.Equal(Created.AddHours(28 + 72), sla.ResolutionDueAt);
        Assert.Equal(SlaState.OnTrack, sla.FirstResponse);
    }

    [Fact]
    public void Time_spent_before_and_after_the_pause_is_added_up()
    {
        // До паузы потрачено 2 часа, после неё прошёл ещё 1 час: осталось 5 из 8, срок не горит
        Assert.Equal(SlaState.OnTrack, Evaluate(TicketStatus.InProgress, TimeSpan.FromHours(31), Pause(2, 30)).FirstResponse);
        // К 35-му часу потрачено 7 из 8: остаётся четверть срока
        Assert.Equal(SlaState.AtRisk, Evaluate(TicketStatus.InProgress, TimeSpan.FromHours(35), Pause(2, 30)).FirstResponse);
        Assert.Equal(SlaState.Breached, Evaluate(TicketStatus.InProgress, TimeSpan.FromHours(37), Pause(2, 30)).FirstResponse);
    }

    [Fact]
    public void Ticket_that_waits_for_the_client_is_paused_and_cannot_breach()
    {
        var sla = Evaluate(TicketStatus.Waiting, TimeSpan.FromHours(500), Pause(2));

        Assert.Equal(SlaState.Paused, sla.FirstResponse);
        Assert.Equal(SlaState.Paused, sla.Resolution);
        Assert.False(sla.IsBreached);
    }

    [Fact]
    public void Open_pause_shows_the_due_date_as_if_it_ended_now()
    {
        var sla = Evaluate(TicketStatus.Waiting, TimeSpan.FromHours(50), Pause(2));

        // До паузы потрачено 2 часа из 8, остаётся 6 часов от текущего момента
        Assert.Equal(Created.AddHours(56), sla.FirstResponseDueAt);
    }

    [Fact]
    public void Several_pauses_accumulate()
    {
        var sla = Evaluate(TicketStatus.InProgress, TimeSpan.FromHours(60), Pause(1, 11), Pause(12, 32));

        // 8 часов срока + 10 + 20 часов ожидания
        Assert.Equal(Created.AddHours(38), sla.FirstResponseDueAt);
    }

    [Fact]
    public void Without_pauses_nothing_changes()
    {
        var withPauses = Evaluate(TicketStatus.Open, TimeSpan.FromHours(3));
        var plain = Sla.Evaluate(TicketStatus.Open, TicketPriority.Normal, Created, null, null, Created.AddHours(3));

        Assert.Equal(plain, withPauses);
    }
}

[Collection(ApiCollection.Name)]
public class WaitingForClientFlowTests(ApiFixture api)
{
    private async Task<(TestUser Admin, TestUser Client, Guid Tenant, Guid Ticket)> WaitingTicketAsync()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");

        var ticket = await client.CreateTicketAsync(tenant);
        await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "InProgress" }, tenant);
        var waiting = await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "Waiting" }, tenant);
        Assert.Equal(HttpStatusCode.OK, waiting.Status);

        return (admin, client, tenant, ticket);
    }

    private static async Task<string?> StatusAsync(TestUser user, Guid tenant, Guid ticket) =>
        (await user.GetAsync($"/api/tickets/{ticket}", tenant)).Value.GetProperty("status").GetString();

    [Fact]
    public async Task Waiting_ticket_has_paused_sla_and_a_waiting_since_time()
    {
        var (admin, _, tenant, ticket) = await WaitingTicketAsync();

        var loaded = await admin.GetAsync($"/api/tickets/{ticket}", tenant);

        Assert.Equal("Waiting", loaded.Value.GetProperty("status").GetString());
        Assert.Equal("Paused", loaded.Value.GetProperty("resolutionSla").GetString());
        Assert.NotEqual(System.Text.Json.JsonValueKind.Null, loaded.Value.GetProperty("waitingSince").ValueKind);
    }

    [Fact]
    public async Task Client_reply_returns_the_ticket_to_work()
    {
        var (admin, client, tenant, ticket) = await WaitingTicketAsync();

        var reply = await client.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Вот скриншот" }, tenant);
        var loaded = await admin.GetAsync($"/api/tickets/{ticket}", tenant);

        Assert.Equal(HttpStatusCode.Created, reply.Status);
        Assert.Equal("InProgress", loaded.Value.GetProperty("status").GetString());
        Assert.NotEqual("Paused", loaded.Value.GetProperty("resolutionSla").GetString());
    }

    [Fact]
    public async Task Staff_comment_and_internal_note_keep_the_ticket_waiting()
    {
        var (admin, _, tenant, ticket) = await WaitingTicketAsync();

        await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Напоминаем" }, tenant);
        await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Заметка", @internal = true }, tenant);

        Assert.Equal("Waiting", await StatusAsync(admin, tenant, ticket));
    }

    [Fact]
    public async Task Client_can_close_a_waiting_ticket_but_not_reopen_it()
    {
        var (admin, client, tenant, ticket) = await WaitingTicketAsync();

        var transitions = await client.GetAsync($"/api/tickets/{ticket}/transitions", tenant);
        var forbidden = await client.PutAsync($"/api/tickets/{ticket}/status", new { status = "InProgress" }, tenant);
        var closed = await client.PutAsync($"/api/tickets/{ticket}/status", new { status = "Closed" }, tenant);

        Assert.Equal(["Closed"], transitions.Value.EnumerateArray().Select(x => x.GetString()!).ToArray());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        Assert.Equal(HttpStatusCode.OK, closed.Status);
        Assert.Equal("Closed", await StatusAsync(admin, tenant, ticket));
    }

    [Fact]
    public async Task Waiting_cannot_be_set_from_open()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        var response = await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "Waiting" }, tenant);

        Assert.Equal(HttpStatusCode.Conflict, response.Status);
    }

    [Fact]
    public async Task History_names_the_status_in_russian()
    {
        var (admin, _, tenant, ticket) = await WaitingTicketAsync();

        var history = await admin.GetAsync($"/api/tickets/{ticket}/history", tenant);
        var texts = history.Value.EnumerateArray().Select(x => x.GetProperty("text").GetString()).ToList();

        Assert.Contains("Статус изменён на «ожидает клиента»", texts);
    }

    [Fact]
    public async Task Dashboard_counts_tickets_that_wait_for_the_client()
    {
        var (admin, _, tenant, _) = await WaitingTicketAsync();

        var dashboard = await admin.GetAsync("/api/dashboard", tenant);

        Assert.Equal(1, dashboard.Value.GetProperty("summary").GetProperty("waitingForClient").GetInt32());
    }
}
