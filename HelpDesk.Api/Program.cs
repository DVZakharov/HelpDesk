using FluentValidation;
using HelpDesk.Api.Common;
using Marten;
using Marten.Newtonsoft;
using Wolverine;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.Http.Newtonsoft;
using Wolverine.Marten;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Подключение к Postgres от Aspire (имя ресурса из AppHost: "helpdesk")
builder.AddNpgsqlDataSource("helpdesk");

builder.Services.AddMarten(opts =>
    {
        opts.DatabaseSchemaName = "helpdesk";
        opts.UseNewtonsoftForSerialization();
        // Все документы по умолчанию привязаны к тенанту (одна база, колонка tenant_id)...
        opts.Policies.AllDocumentsAreMultiTenanted();
        // ...кроме глобальных: организации и членство
        opts.Schema.For<HelpDesk.Api.Features.Tenants.Tenant>().SingleTenanted();
        opts.Schema.For<HelpDesk.Api.Features.Tenants.Membership>().SingleTenanted();
    })
    .UseLightweightSessions()
    .UseNpgsqlDataSource()
    .IntegrateWithWolverine();

builder.Host.UseWolverine();
builder.Services.AddWolverineHttp();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddAuthentication()
    .AddKeycloakJwtBearer(serviceName: "keycloak", realm: "helpdesk", options =>
    {
        options.Audience = "helpdesk-api";
        options.MapInboundClaims = false;
        if (builder.Environment.IsDevelopment())
        {
            options.RequireHttpsMetadata = false;
        }
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseAuthentication();
app.UseAuthorization();

app.MapWolverineEndpoints(opts =>
{
    // Тенант определяется из заголовка (понадобится со следующего шага)
    opts.TenantId.IsRequestHeaderValue("X-Tenant-Id");
    // Ошибки FluentValidation превращаются в 400 ProblemDetails
    opts.UseFluentValidationProblemDetailMiddleware();
    opts.UseNewtonsoftJsonForSerialization(JsonDefaults.Apply);
});

app.Run();