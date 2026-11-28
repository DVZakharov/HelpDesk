using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using JasperFx.Events.Projections;
using JasperFx.MultiTenancy;
using Marten;
using Marten.Newtonsoft;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Wolverine;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.Http.Newtonsoft;
using Wolverine.Marten;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Подключение к Postgres от Aspire (имя ресурса из AppHost: "helpdesk")
builder.AddNpgsqlDataSource("helpdesk");

builder.Services.AddTenantAuthorization();

builder.Services.AddMarten(opts =>
    {
        opts.DatabaseSchemaName = "helpdesk";
        opts.UseNewtonsoftForSerialization();
        
        opts.Events.TenancyStyle = TenancyStyle.Conjoined;
        opts.Projections.Snapshot<Ticket>(SnapshotLifecycle.Inline);
        // Все документы по умолчанию привязаны к тенанту (одна база, колонка tenant_id)...
        opts.Policies.AllDocumentsAreMultiTenanted();
        // ...кроме глобальных: организации и членство
        opts.Schema.For<HelpDesk.Api.Features.Tenants.Tenant>().SingleTenanted();
        opts.Schema.For<HelpDesk.Api.Features.Tenants.Membership>().SingleTenanted();
        opts.Schema.For<HelpDesk.Api.Features.Tenants.TenantSlug>().SingleTenanted();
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

var keycloakUrl = builder.Configuration["services:keycloak:https:0"] ?? "https://localhost:8000";
var tokenUrl = new Uri($"{keycloakUrl}/realms/helpdesk/protocol/openid-connect/token");

builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
        {
            ["OAuth2"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Flows = new OpenApiOAuthFlows
                {
                    Password = new OpenApiOAuthFlow
                    {
                        TokenUrl = tokenUrl,
                        Scopes = new Dictionary<string, string> { ["openid"] = "OpenID" }
                    }
                }
            },
            ["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header
            }
        };
        document.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("OAuth2", document)] = ["openid"]
            },
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = []
            }
        ];
        return Task.CompletedTask;
    });

    options.AddOperationTransformer((operation, context, ct) =>
    {
        var path = context.Description.RelativePath ?? "";
        if (!path.StartsWith("api/tickets") && !path.StartsWith("api/tenant/")) return Task.CompletedTask;
        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = "X-Tenant-Id",
            In = ParameterLocation.Header,
            Required = true,
            Description = "Slug организации, например acme",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String }
        });
        return Task.CompletedTask;
    });
});

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                                   // спецификация: /openapi/v1.json
    app.MapScalarApiReference(o => o
        .WithTitle("HelpDesk API")
        .AddPreferredSecuritySchemes("OAuth2")
        .AddPasswordFlow("OAuth2", flow =>
        {
            flow.ClientId = "helpdesk-dev";
            flow.Username = "alice";       // предзаполнение: тестовые данные из realm, меняются прямо в интерфейсе
            flow.Password = "alice123";
            flow.SelectedScopes = ["openid"];
        }));
}

app.MapWolverineEndpoints(opts =>
{
    // Тенант определяется из заголовка (понадобится со следующего шага)
    opts.TenantId.IsRequestHeaderValue("X-Tenant-Id");
    // Ошибки FluentValidation превращаются в 400 ProblemDetails
    opts.UseFluentValidationProblemDetailMiddleware();
    opts.UseNewtonsoftJsonForSerialization(JsonDefaults.Apply);
});

app.Run();