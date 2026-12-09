using System.Net;
using System.Text.Json;
using Xunit;

namespace HelpDesk.Api.Tests;

// Бизнес-правила, которые уже ломались или легко сломаются при рефакторинге
[Collection(ApiCollection.Name)]
public class WorkflowTests(ApiFixture api)
{
    private static string? StringOrNull(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    [Fact]
    public async Task Client_can_only_close_own_ticket()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var transitions = await client.GetAsync($"/api/tickets/{ticket}/transitions", tenant);
        var forbidden = await client.PutAsync($"/api/tickets/{ticket}/status", new { status = "InProgress" }, tenant);
        var closed = await client.PutAsync($"/api/tickets/{ticket}/status", new { status = "Closed" }, tenant);

        Assert.Equal(["Closed"], transitions.Value.EnumerateArray().Select(x => x.GetString()).ToArray());
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.Status);
        Assert.Equal(HttpStatusCode.OK, closed.Status);
    }

    [Fact]
    public async Task Staff_follows_the_status_transitions()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        // Из «Открыт» нельзя сразу в «Решён»
        var invalid = await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "Resolved" }, tenant);
        var toProgress = await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "InProgress" }, tenant);
        var toResolved = await admin.PutAsync($"/api/tickets/{ticket}/status", new { status = "Resolved" }, tenant);

        Assert.Equal(HttpStatusCode.Conflict, invalid.Status);
        Assert.Equal(HttpStatusCode.OK, toProgress.Status);
        Assert.Equal(HttpStatusCode.OK, toResolved.Status);
        Assert.Equal("Resolved", toResolved.Value.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Closing_without_resolving_does_not_set_resolved_time()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var closedOnly = await admin.CreateTicketAsync(tenant, "Закрыт без решения");
        var resolvedThenClosed = await admin.CreateTicketAsync(tenant, "Решён и закрыт");

        await admin.PutAsync($"/api/tickets/{closedOnly}/status", new { status = "Closed" }, tenant);

        await admin.PutAsync($"/api/tickets/{resolvedThenClosed}/status", new { status = "InProgress" }, tenant);
        await admin.PutAsync($"/api/tickets/{resolvedThenClosed}/status", new { status = "Resolved" }, tenant);
        await admin.PutAsync($"/api/tickets/{resolvedThenClosed}/status", new { status = "Closed" }, tenant);

        var first = await admin.GetAsync($"/api/tickets/{closedOnly}", tenant);
        var second = await admin.GetAsync($"/api/tickets/{resolvedThenClosed}", tenant);

        Assert.Null(StringOrNull(first.Value, "resolvedAt"));
        Assert.NotNull(StringOrNull(second.Value, "resolvedAt"));
    }

    [Fact]
    public async Task Invitation_can_be_accepted_only_once()
    {
        var admin = api.NewUser("admin");
        var first = api.NewUser("first");
        var second = api.NewUser("second");
        var tenant = await admin.CreateTenantAsync();

        var invitation = await admin.PostAsync("/api/invitations", new { role = "agent" }, tenant);
        var code = invitation.Value.GetProperty("code").GetGuid();

        var accepted = await first.PostAsync($"/api/invitations/{code}/accept");
        var again = await second.PostAsync($"/api/invitations/{code}/accept");

        Assert.Equal(HttpStatusCode.OK, accepted.Status);
        Assert.Equal(HttpStatusCode.Conflict, again.Status);
    }

    [Fact]
    public async Task Concurrent_acceptance_of_one_invitation_lets_only_one_in()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var invitation = await admin.PostAsync("/api/invitations", new { role = "admin" }, tenant);
        var code = invitation.Value.GetProperty("code").GetGuid();

        var users = Enumerable.Range(0, 6).Select(i => api.NewUser($"racer{i}")).ToList();
        var results = await Task.WhenAll(users.Select(u => u.PostAsync($"/api/invitations/{code}/accept")));

        Assert.Equal(1, results.Count(r => r.Status == HttpStatusCode.OK));
        Assert.All(results.Where(r => r.Status != HttpStatusCode.OK), r => Assert.Equal(HttpStatusCode.Conflict, r.Status));
    }

    [Fact]
    public async Task Demoted_agent_is_removed_from_tickets()
    {
        var admin = api.NewUser("admin");
        var agent = api.NewUser("agent");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(agent, tenant, "agent");
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var assigned = await admin.PutAsync($"/api/tickets/{ticket}/assignee", new { agentId = agent.Id }, tenant);
        Assert.Equal(agent.Id, assigned.Value.GetProperty("assigneeId").GetString());

        var demoted = await admin.PutAsync($"/api/members/{agent.Id}/role", new { role = "client" }, tenant);
        var after = await admin.GetAsync($"/api/tickets/{ticket}", tenant);

        Assert.Equal(HttpStatusCode.OK, demoted.Status);
        Assert.Null(StringOrNull(after.Value, "assigneeId"));
    }

    [Fact]
    public async Task Removed_agent_is_removed_from_tickets_and_loses_access()
    {
        var admin = api.NewUser("admin");
        var agent = api.NewUser("agent");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(agent, tenant, "agent");
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);
        await admin.PutAsync($"/api/tickets/{ticket}/assignee", new { agentId = agent.Id }, tenant);

        var removed = await admin.DeleteAsync($"/api/members/{agent.Id}", tenant);
        var after = await admin.GetAsync($"/api/tickets/{ticket}", tenant);
        var agentAfter = await agent.GetAsync("/api/tickets", tenant);

        Assert.Equal(HttpStatusCode.OK, removed.Status);
        Assert.Null(StringOrNull(after.Value, "assigneeId"));
        Assert.Equal(HttpStatusCode.Forbidden, agentAfter.Status);
    }

    [Fact]
    public async Task Organization_always_keeps_an_admin()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();

        var demote = await admin.PutAsync($"/api/members/{admin.Id}/role", new { role = "agent" }, tenant);
        var remove = await admin.DeleteAsync($"/api/members/{admin.Id}", tenant);
        var stillAdmin = await admin.GetAsync("/api/members", tenant);

        Assert.Equal(HttpStatusCode.Conflict, demote.Status);
        Assert.Equal(HttpStatusCode.Conflict, remove.Status);
        Assert.Equal(HttpStatusCode.OK, stillAdmin.Status);
    }

    [Fact]
    public async Task Validation_errors_use_the_common_format()
    {
        var user = api.NewUser("user");

        var response = await user.PostAsync("/api/tenants", new { name = "", slug = "Плохой Slug" });

        Assert.Equal(HttpStatusCode.BadRequest, response.Status);
        Assert.Equal(400, response.Body.GetProperty("code").GetInt32());
        Assert.False(response.Body.GetProperty("isSuccess").GetBoolean());
        Assert.False(string.IsNullOrEmpty(response.Body.GetProperty("message").GetString()));
        Assert.NotEmpty(response.Body.GetProperty("errors").EnumerateArray());
    }

    [Fact]
    public async Task Comments_load_newest_first_and_older_on_demand()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);
        for (var i = 1; i <= 5; i++)
        {
            var added = await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = $"Комментарий {i}" }, tenant);
            Assert.Equal(HttpStatusCode.Created, added.Status);
        }

        var latest = await admin.GetAsync($"/api/tickets/{ticket}/comments?pageSize=2", tenant);
        var texts = latest.Items.Select(c => c.GetProperty("text").GetString()).ToArray();

        // Последние два, внутри страницы от старых к новым
        Assert.Equal(["Комментарий 4", "Комментарий 5"], texts);
        Assert.Equal(5, latest.Value.GetProperty("total").GetInt32());
        Assert.Equal(2, latest.Value.GetProperty("pageSize").GetInt32());

        // Что запрашивать дальше, говорит сам ответ
        var next = latest.Value.GetProperty("nextBefore").GetString()!;
        var older = await admin.GetAsync(
            $"/api/tickets/{ticket}/comments?pageSize=10&before={Uri.EscapeDataString(next)}", tenant);

        Assert.Equal(["Комментарий 1", "Комментарий 2", "Комментарий 3"],
            older.Items.Select(c => c.GetProperty("text").GetString()).ToArray());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, older.Value.GetProperty("nextBefore").ValueKind);   // дальше нечего
    }

    [Fact]
    public async Task Comments_can_be_walked_page_by_page_with_the_cursor_from_the_response()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);
        for (var i = 1; i <= 5; i++)
        {
            await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = $"Комментарий {i}" }, tenant);
        }

        var pages = new List<string[]>();
        string? before = null;
        do
        {
            var url = $"/api/tickets/{ticket}/comments?pageSize=2" +
                      (before is null ? "" : $"&before={Uri.EscapeDataString(before)}");
            var page = await admin.GetAsync(url, tenant);
            pages.Add([.. page.Items.Select(c => c.GetProperty("text").GetString()!)]);

            var cursor = page.Value.GetProperty("nextBefore");
            before = cursor.ValueKind == System.Text.Json.JsonValueKind.Null ? null : cursor.GetString();
        } while (before is not null && pages.Count < 10);   // предохранитель от бесконечного цикла

        // Страницы идут от новых к старым, и ничего не потеряно и не повторено
        Assert.Equal(3, pages.Count);
        Assert.Equal(["Комментарий 1", "Комментарий 2", "Комментарий 3", "Комментарий 4", "Комментарий 5"],
            Enumerable.Reverse(pages).SelectMany(p => p).ToArray());
    }

    [Fact]
    public async Task Comment_page_size_is_limited_and_reported()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        var huge = await admin.GetAsync($"/api/tickets/{ticket}/comments?pageSize=1000", tenant);
        var zero = await admin.GetAsync($"/api/tickets/{ticket}/comments?pageSize=0", tenant);

        Assert.Equal(200, huge.Value.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, zero.Value.GetProperty("pageSize").GetInt32());
    }
}
