using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Xunit;

namespace HelpDesk.Api.Tests;

// Ответ API: все ответы приходят в виде { code, message?, value?, errors? }
public record ApiResponse(HttpStatusCode Status, JsonElement Body)
{
    public JsonElement Value => Body.GetProperty("value");

    public Guid Id => Value.GetProperty("id").GetGuid();

    public IReadOnlyList<JsonElement> Items => [.. Value.GetProperty("items").EnumerateArray()];

    public IReadOnlyList<Guid> ItemIds => [.. Items.Select(i => i.GetProperty("id").GetGuid())];
}

// Пользователь тестового приложения и его запросы. Тенант передаётся так же, как в настоящем клиенте: заголовком X-Tenant-Id
public class TestUser(HttpClient http, string id)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public string Id { get; } = id;

    // Если задано, уходит в токен как имя (по умолчанию имя совпадает с Id)
    public string? DisplayName { get; set; }

    public async Task<ApiResponse> SendAsync(HttpMethod method, string url, Guid? tenant = null, object? body = null,
        string? rawTenantHeader = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Add(TestAuthHandler.UserHeader, Id);
        if (DisplayName is not null)
        {
            request.Headers.Add(TestAuthHandler.NameHeader, Uri.EscapeDataString(DisplayName));
        }

        var tenantHeader = rawTenantHeader ?? tenant?.ToString();
        if (tenantHeader is not null)
        {
            request.Headers.Add("X-Tenant-Id", tenantHeader);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        using var response = await http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var json = string.IsNullOrWhiteSpace(text) ? JsonDocument.Parse("{}").RootElement : JsonDocument.Parse(text).RootElement.Clone();
        return new ApiResponse(response.StatusCode, json);
    }

    public Task<ApiResponse> GetAsync(string url, Guid? tenant = null) => SendAsync(HttpMethod.Get, url, tenant);

    public Task<ApiResponse> PostAsync(string url, object? body = null, Guid? tenant = null) =>
        SendAsync(HttpMethod.Post, url, tenant, body);

    public Task<ApiResponse> PutAsync(string url, object body, Guid? tenant = null) =>
        SendAsync(HttpMethod.Put, url, tenant, body);

    public Task<ApiResponse> DeleteAsync(string url, Guid? tenant = null) => SendAsync(HttpMethod.Delete, url, tenant);

    // --- Сценарные помощники: подготовка данных, с проверкой, что подготовка сама прошла ---

    public async Task<Guid> CreateTenantAsync()
    {
        var slug = "t" + Guid.NewGuid().ToString("N")[..12];
        var response = await PostAsync("/api/tenants", new { name = "Тест " + slug, slug });
        Assert.Equal(HttpStatusCode.Created, response.Status);
        return response.Id;
    }

    // Приглашает нового участника в организацию (этот пользователь должен быть там админом) с указанной ролью
    public async Task JoinAsync(TestUser invited, Guid tenant, string role)
    {
        var invitation = await PostAsync("/api/invitations", new { role }, tenant);
        Assert.Equal(HttpStatusCode.Created, invitation.Status);

        var code = invitation.Value.GetProperty("code").GetGuid();
        var accepted = await invited.PostAsync($"/api/invitations/{code}/accept");
        Assert.Equal(HttpStatusCode.OK, accepted.Status);
    }

    public async Task<Guid> CreateTicketAsync(Guid tenant, string subject = "Не работает вход")
    {
        var response = await PostAsync("/api/tickets",
            new { subject, description = "Подробности: после ввода пароля страница не открывается" }, tenant);
        Assert.Equal(HttpStatusCode.Created, response.Status);
        return response.Value.GetProperty("id").GetGuid();
    }
}
