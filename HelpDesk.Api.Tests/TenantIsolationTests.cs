using System.Net;
using Xunit;

namespace HelpDesk.Api.Tests;

// Главное свойство системы: данные одной организации недоступны из другой, а клиент видит только своё
[Collection(ApiCollection.Name)]
public class TenantIsolationTests(ApiFixture api)
{
    [Fact]
    public async Task Ticket_of_another_tenant_is_not_found()
    {
        var adminA = api.NewUser("admin-a");
        var adminB = api.NewUser("admin-b");
        var tenantA = await adminA.CreateTenantAsync();
        var tenantB = await adminB.CreateTenantAsync();
        var ticketA = await adminA.CreateTicketAsync(tenantA);

        // Админ чужой организации просит тикет из своей организации по чужому Id: тикета для него нет
        var response = await adminB.GetAsync($"/api/tickets/{ticketA}", tenantB);

        Assert.Equal(HttpStatusCode.NotFound, response.Status);
    }

    [Fact]
    public async Task Everything_around_a_ticket_of_another_tenant_is_not_found()
    {
        var adminA = api.NewUser("admin-a");
        var adminB = api.NewUser("admin-b");
        var tenantA = await adminA.CreateTenantAsync();
        var tenantB = await adminB.CreateTenantAsync();
        var ticketA = await adminA.CreateTicketAsync(tenantA);

        foreach (var url in new[]
                 {
                     $"/api/tickets/{ticketA}/comments",
                     $"/api/tickets/{ticketA}/history",
                     $"/api/tickets/{ticketA}/attachments",
                     $"/api/tickets/{ticketA}/transitions",
                 })
        {
            var response = await adminB.GetAsync(url, tenantB);
            Assert.True(response.Status == HttpStatusCode.NotFound, $"{url} вернул {(int)response.Status}");
        }

        var comment = await adminB.PostAsync($"/api/tickets/{ticketA}/comments", new { text = "чужой комментарий" }, tenantB);
        Assert.Equal(HttpStatusCode.NotFound, comment.Status);

        var status = await adminB.PutAsync($"/api/tickets/{ticketA}/status", new { status = "Closed" }, tenantB);
        Assert.Equal(HttpStatusCode.NotFound, status.Status);
    }

    [Fact]
    public async Task Ticket_list_contains_only_own_tenant()
    {
        var adminA = api.NewUser("admin-a");
        var adminB = api.NewUser("admin-b");
        var tenantA = await adminA.CreateTenantAsync();
        var tenantB = await adminB.CreateTenantAsync();
        var ticketA = await adminA.CreateTicketAsync(tenantA, "Тикет организации A");
        var ticketB = await adminB.CreateTicketAsync(tenantB, "Тикет организации B");

        var listA = await adminA.GetAsync("/api/tickets", tenantA);
        var listB = await adminB.GetAsync("/api/tickets", tenantB);

        Assert.Equal([ticketA], listA.ItemIds);
        Assert.Equal([ticketB], listB.ItemIds);
    }

    [Fact]
    public async Task Non_member_cannot_act_in_a_tenant()
    {
        var adminA = api.NewUser("admin-a");
        var stranger = api.NewUser("stranger");
        var tenantA = await adminA.CreateTenantAsync();
        var ticketA = await adminA.CreateTicketAsync(tenantA);

        // Заголовок X-Tenant-Id сам по себе доступа не даёт: нужно членство
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync("/api/tickets", tenantA)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync($"/api/tickets/{ticketA}", tenantA)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync("/api/members", tenantA)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.GetAsync("/api/dashboard", tenantA)).Status);
    }

    [Fact]
    public async Task Member_of_one_tenant_cannot_use_another_tenant_header()
    {
        var adminA = api.NewUser("admin-a");
        var adminB = api.NewUser("admin-b");
        var tenantA = await adminA.CreateTenantAsync();
        await adminB.CreateTenantAsync();

        var response = await adminB.GetAsync("/api/tickets", tenantA);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    [Theory]
    [InlineData("upper")]
    [InlineData("braces")]
    [InlineData("no-hyphens")]
    [InlineData("empty")]
    public async Task Tenant_header_must_be_a_canonical_guid(string form)
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();

        // Один и тот же тенант не должен получаться в разных написаниях: данные разъехались бы по разным тенантам Marten
        var header = form switch
        {
            "upper" => tenant.ToString().ToUpperInvariant(),
            "braces" => $"{{{tenant}}}",
            "no-hyphens" => tenant.ToString("N"),
            _ => "",
        };

        var response = await admin.SendAsync(HttpMethod.Get, "/api/tickets", rawTenantHeader: header);

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    [Fact]
    public async Task Request_without_tenant_header_is_forbidden()
    {
        var admin = api.NewUser("admin");
        await admin.CreateTenantAsync();

        var response = await admin.GetAsync("/api/tickets");

        Assert.Equal(HttpStatusCode.Forbidden, response.Status);
    }

    [Fact]
    public async Task Anonymous_request_is_unauthorized()
    {
        var anonymous = new TestUser(api.CreateClient(), "");

        var response = await anonymous.GetAsync("/api/tickets");

        Assert.Equal(HttpStatusCode.Unauthorized, response.Status);
    }

    [Fact]
    public async Task Client_sees_only_own_tickets()
    {
        var admin = api.NewUser("admin");
        var client1 = api.NewUser("client1");
        var client2 = api.NewUser("client2");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client1, tenant, "client");
        await admin.JoinAsync(client2, tenant, "client");
        var ticket1 = await client1.CreateTicketAsync(tenant, "Тикет первого клиента");
        var ticket2 = await client2.CreateTicketAsync(tenant, "Тикет второго клиента");

        var list1 = await client1.GetAsync("/api/tickets", tenant);
        var foreign = await client1.GetAsync($"/api/tickets/{ticket2}", tenant);
        var foreignComments = await client1.GetAsync($"/api/tickets/{ticket2}/comments", tenant);
        var adminList = await admin.GetAsync("/api/tickets", tenant);

        Assert.Equal([ticket1], list1.ItemIds);
        Assert.Equal(HttpStatusCode.NotFound, foreign.Status);
        Assert.Equal(HttpStatusCode.NotFound, foreignComments.Status);
        Assert.Equal(2, adminList.ItemIds.Count);
    }

    [Fact]
    public async Task Client_does_not_see_internal_notes()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var note = await admin.PostAsync($"/api/tickets/{ticket}/comments",
            new { text = "Внутренняя заметка для своих", @internal = true }, tenant);
        var reply = await admin.PostAsync($"/api/tickets/{ticket}/comments",
            new { text = "Ответ клиенту", @internal = false }, tenant);
        Assert.Equal(HttpStatusCode.Created, note.Status);
        Assert.Equal(HttpStatusCode.Created, reply.Status);

        var seenByClient = await client.GetAsync($"/api/tickets/{ticket}/comments", tenant);
        var seenByAdmin = await admin.GetAsync($"/api/tickets/{ticket}/comments", tenant);

        Assert.Equal(1, seenByClient.Items.Count);
        Assert.Equal("Ответ клиенту", seenByClient.Items[0].GetProperty("text").GetString());
        Assert.Equal(2, seenByAdmin.Items.Count);
    }

    [Fact]
    public async Task Client_cannot_use_staff_endpoints()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/members", tenant)).Status);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/dashboard", tenant)).Status);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync("/api/invitations", new { role = "admin" }, tenant)).Status);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsync($"/api/tickets/{ticket}/assignee", new { agentId = client.Id }, tenant)).Status);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PutAsync($"/api/members/{admin.Id}/role", new { role = "client" }, tenant)).Status);
    }
}
