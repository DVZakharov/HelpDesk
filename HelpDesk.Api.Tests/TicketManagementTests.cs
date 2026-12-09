using System.Net;
using Xunit;

namespace HelpDesk.Api.Tests;

// Смена приоритета, снятие исполнителя и актуальное имя участника
[Collection(ApiCollection.Name)]
public class TicketManagementTests(ApiFixture api)
{
    private static string[] HistoryTypes(ApiResponse history) =>
        [.. history.Value.EnumerateArray().Select(h => h.GetProperty("type").GetString()!)];

    [Fact]
    public async Task Staff_can_change_priority_and_history_records_it()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        var changed = await admin.PutAsync($"/api/tickets/{ticket}/priority", new { priority = "Urgent" }, tenant);
        var same = await admin.PutAsync($"/api/tickets/{ticket}/priority", new { priority = "Urgent" }, tenant);
        var history = await admin.GetAsync($"/api/tickets/{ticket}/history", tenant);

        Assert.Equal(HttpStatusCode.OK, changed.Status);
        Assert.Equal("Urgent", changed.Value.GetProperty("priority").GetString());
        Assert.Equal(HttpStatusCode.OK, same.Status);
        Assert.Single(HistoryTypes(history), "priorityChanged");   // повтор того же значения событие не создаёт
    }

    [Fact]
    public async Task Client_cannot_change_priority()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var response = await client.PutAsync($"/api/tickets/{ticket}/priority", new { priority = "Urgent" }, tenant);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    [Fact]
    public async Task Priority_of_closed_ticket_cannot_be_changed()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);
        await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "Closed" }, tenant);

        var response = await admin.PutAsync($"/api/tickets/{ticket}/priority", new { priority = "High" }, tenant);

        Assert.Equal(HttpStatusCode.Conflict, response.Status);
    }

    [Fact]
    public async Task Unknown_priority_is_rejected()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        var response = await admin.PutAsync($"/api/tickets/{ticket}/priority", new { priority = 42 }, tenant);

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
    }

    [Fact]
    public async Task Staff_can_unassign_and_repeat_is_harmless()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);
        await admin.PutAsync($"/api/tickets/{ticket}/assignee", new { agentId = admin.Id }, tenant);

        var unassigned = await admin.DeleteAsync($"/api/tickets/{ticket}/assignee", tenant);
        var again = await admin.DeleteAsync($"/api/tickets/{ticket}/assignee", tenant);
        var history = await admin.GetAsync($"/api/tickets/{ticket}/history", tenant);

        Assert.Equal(HttpStatusCode.OK, unassigned.Status);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, unassigned.Value.GetProperty("assigneeId").ValueKind);
        Assert.Equal(HttpStatusCode.OK, again.Status);
        Assert.Single(HistoryTypes(history), "unassigned");
    }

    [Fact]
    public async Task Client_cannot_unassign()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var response = await client.DeleteAsync($"/api/tickets/{ticket}/assignee", tenant);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    [Fact]
    public async Task Member_name_follows_the_identity_provider_after_whoami()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();

        admin.DisplayName = "Renamed Admin";
        var whoami = await admin.GetAsync("/api/tenant/whoami", tenant);
        var members = await admin.GetAsync("/api/members", tenant);

        Assert.Equal(HttpStatusCode.OK, whoami.Status);
        Assert.Equal("admin", whoami.Value.GetProperty("role").GetString());
        var me = members.Value.EnumerateArray().Single(m => m.GetProperty("userId").GetString() == admin.Id);
        Assert.Equal("Renamed Admin", me.GetProperty("displayName").GetString());
    }
}
