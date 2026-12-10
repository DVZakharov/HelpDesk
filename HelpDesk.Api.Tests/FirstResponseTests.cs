using System.Net;
using System.Text.Json;
using Xunit;

namespace HelpDesk.Api.Tests;

[Collection(ApiCollection.Name)]
public class FirstResponseTests(ApiFixture api)
{
    private static bool HasFirstResponse(ApiResponse ticket) =>
        ticket.Value.TryGetProperty("firstResponseAt", out var p) && p.ValueKind != JsonValueKind.Null;

    [Fact]
    public async Task Only_a_public_staff_comment_counts_as_the_first_response()
    {
        var admin = api.NewUser("admin");
        var client = api.NewUser("client");
        var tenant = await admin.CreateTenantAsync();
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        var byAuthor = await client.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Уточнение от автора" }, tenant);
        Assert.Equal(HttpStatusCode.Created, byAuthor.Status);
        Assert.False(HasFirstResponse(await client.GetAsync($"/api/tickets/{ticket}", tenant)));

        var note = await admin.PostAsync($"/api/tickets/{ticket}/comments",
            new { text = "Заметка для своих", @internal = true }, tenant);
        Assert.Equal(HttpStatusCode.Created, note.Status);
        Assert.False(HasFirstResponse(await admin.GetAsync($"/api/tickets/{ticket}", tenant)));

        var answer = await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Уже смотрим" }, tenant);
        Assert.Equal(HttpStatusCode.Created, answer.Status);

        var after = await client.GetAsync($"/api/tickets/{ticket}", tenant);
        Assert.True(HasFirstResponse(after));
        Assert.Equal("Met", after.Value.GetProperty("firstResponseSla").GetString());
    }

    [Fact]
    public async Task Following_staff_comments_do_not_move_the_first_response_time()
    {
        var admin = api.NewUser("admin");
        var tenant = await admin.CreateTenantAsync();
        var client = api.NewUser("client");
        await admin.JoinAsync(client, tenant, "client");
        var ticket = await client.CreateTicketAsync(tenant);

        await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Первый ответ" }, tenant);
        var first = (await admin.GetAsync($"/api/tickets/{ticket}", tenant)).Value.GetProperty("firstResponseAt").GetDateTimeOffset();

        await admin.PostAsync($"/api/tickets/{ticket}/comments", new { text = "Второй ответ" }, tenant);
        var second = (await admin.GetAsync($"/api/tickets/{ticket}", tenant)).Value.GetProperty("firstResponseAt").GetDateTimeOffset();

        Assert.Equal(first, second);
    }
}
