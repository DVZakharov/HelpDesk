using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;

namespace HelpDesk.Api.Tests;

public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    private HttpClient? _client;
    private readonly Dictionary<string, string?> _previousEnvironment = [];

    // Конфигурация читается при построении приложения в Program.cs, поэтому передаём её переменными окружения;
    // прежние значения запоминаем и возвращаем при завершении, чтобы не влиять на другие тесты процесса
    private void SetEnvironment(string name, string value)
    {
        _previousEnvironment.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        SetEnvironment("ConnectionStrings__helpdesk", _postgres.GetConnectionString());
        SetEnvironment("ConnectionStrings__rustfs",
            "Endpoint=http://localhost:9;AccessKey=test;SecretKey=test");   // вложения в этих тестах не используются
        SetEnvironment("services__keycloak__http__0", "http://localhost:9");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(TestAuthHandler.Scheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { });
        });
    }

    public TestUser NewUser(string? name = null) =>
        new(_client ??= CreateClient(), $"{name ?? "user"}-{Guid.NewGuid():N}");

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();

        foreach (var (name, value) in _previousEnvironment)
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
