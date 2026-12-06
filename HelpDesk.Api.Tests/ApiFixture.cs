using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Xunit;

namespace HelpDesk.Api.Tests;

// Настоящий API в памяти и настоящий PostgreSQL в контейнере (нужен запущенный Docker).
// Один экземпляр на все тесты: поднимать базу и приложение для каждого теста слишком долго,
// а тесты друг другу не мешают, потому что каждый создаёт собственные организации и пользователей
public class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:17-alpine")
        .Build();

    private HttpClient? _client;

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Через переменные окружения: их видит и код регистрации сервисов в Program.cs, который читает
        // конфигурацию до построения приложения
        Environment.SetEnvironmentVariable("ConnectionStrings__helpdesk", _postgres.GetConnectionString());
        Environment.SetEnvironmentVariable("ConnectionStrings__rustfs",
            "Endpoint=http://localhost:9;AccessKey=test;SecretKey=test");   // вложения в этих тестах не используются
        Environment.SetEnvironmentVariable("services__keycloak__http__0", "http://localhost:9");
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
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}
