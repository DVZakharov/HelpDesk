using System.Net;
using Xunit;

namespace HelpDesk.Api.Tests;

[Collection(ApiCollection.Name)]
public class TenantSettingsTests(ApiFixture api)
{
    private static object Settings(string name, int normalResponseHours = 8, bool workingHours = false) => new
    {
        name,
        sla = new
        {
            urgent = new { firstResponseHours = 1, resolutionHours = 4 },
            high = new { firstResponseHours = 4, resolutionHours = 24 },
            normal = new { firstResponseHours = normalResponseHours, resolutionHours = 72 },
            low = new { firstResponseHours = 24, resolutionHours = 168 },
            hours = new { enabled = workingHours, timeZone = "UTC", days = new[] { 1, 2, 3, 4, 5 }, startMinute = 540, endMinute = 1080 }
        }
    };

    [Fact]
    public async Task Admin_sees_default_settings()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();

        var response = await admin.GetAsync("/api/tenant/settings", tenant);

        Assert.Equal(HttpStatusCode.OK, response.Status);
        Assert.True(response.Value.GetProperty("isDefaultSla").GetBoolean());
        Assert.Equal(8, response.Value.GetProperty("sla").GetProperty("normal").GetProperty("firstResponseHours").GetInt32());
    }

    [Fact]
    public async Task Admin_can_rename_and_change_sla()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var ticket = await admin.CreateTicketAsync(tenant);

        var saved = await admin.PutAsync("/api/tenant/settings", Settings("Новое название", normalResponseHours: 2), tenant);
        var loaded = await admin.GetAsync($"/api/tickets/{ticket}", tenant);
        var mine = await admin.GetAsync("/api/tenants/mine");

        Assert.Equal(HttpStatusCode.OK, saved.Status);
        Assert.False(saved.Value.GetProperty("isDefaultSla").GetBoolean());

        var created = loaded.Value.GetProperty("createdAt").GetDateTimeOffset();
        var due = loaded.Value.GetProperty("firstResponseDueAt").GetDateTimeOffset();
        Assert.Equal(TimeSpan.FromHours(2), due - created);

        var names = mine.Value.EnumerateArray().Select(t => t.GetProperty("name").GetString());
        Assert.Contains("Новое название", names);
    }

    [Fact]
    public async Task Client_and_agent_cannot_use_settings()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var agent = api.NewUser("agent");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        await admin.JoinAsync(agent, tenant, "agent");

        var clientRead = await client.GetAsync("/api/tenant/settings", tenant);
        var agentWrite = await agent.PutAsync("/api/tenant/settings", Settings("Взлом"), tenant);

        Assert.Equal(HttpStatusCode.Forbidden, clientRead.Status);
        Assert.Equal(HttpStatusCode.Forbidden, agentWrite.Status);
    }

    [Fact]
    public async Task Invalid_sla_is_rejected()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();

        var zero = await admin.PutAsync("/api/tenant/settings", Settings("Орг", normalResponseHours: 0), tenant);
        var tooLong = await admin.PutAsync("/api/tenant/settings", Settings("Орг", normalResponseHours: 100), tenant);

        Assert.Equal(HttpStatusCode.BadRequest, zero.Status);
        // Срок первого ответа (100 ч) больше срока решения (72 ч)
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.Status);
    }

    [Fact]
    public async Task Settings_are_isolated_between_tenants()
    {
        var admin = api.NewUser("admin");
        var other = api.NewUser("other");
        var tenant = await admin.CreateTenantAsync();
        var otherTenant = await other.CreateTenantAsync();

        await admin.PutAsync("/api/tenant/settings", Settings("Первая", normalResponseHours: 3), tenant);
        var theirs = await other.GetAsync("/api/tenant/settings", otherTenant);
        var crossTenant = await other.GetAsync("/api/tenant/settings", tenant);

        Assert.True(theirs.Value.GetProperty("isDefaultSla").GetBoolean());
        Assert.Equal(HttpStatusCode.Forbidden, crossTenant.Status);
    }
}
