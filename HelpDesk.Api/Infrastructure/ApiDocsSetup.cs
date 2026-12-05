using System.Text.Json.Serialization;
using Microsoft.OpenApi;
using Scalar.AspNetCore;

namespace HelpDesk.Api.Infrastructure;

public static class ApiDocsSetup
{
    public static WebApplicationBuilder AddHelpDeskApiDocs(this WebApplicationBuilder builder)
    {
        // Адрес Keycloak подставляет Aspire; запасной вариант для запуска без AppHost
        var keycloakUrl = builder.Configuration["services:keycloak:http:0"] ?? "https://localhost:8000";
        var tokenUrl = new Uri($"{keycloakUrl}/realms/helpdesk/protocol/openid-connect/token");

        // Реальные ответы API содержат enum строками (см. JsonDefaults), и в схеме они тоже должны быть строками.
        // Эта настройка влияет только на описание API, сами ответы пишет Newtonsoft
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddOpenApi(options =>
        {
            // Кнопка Authorize: вход по логину и паролю (OAuth2) или ручной Bearer-токен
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

            // Поле X-Tenant-Id у тенантных эндпоинтов
            options.AddOperationTransformer((operation, context, ct) =>
            {
                if (!RequiresTenantHeader(context.Description.RelativePath ?? "")) return Task.CompletedTask;

                operation.Parameters ??= [];
                operation.Parameters.Add(new OpenApiParameter
                {
                    Name = TenantAccess.Header,
                    In = ParameterLocation.Header,
                    Required = true,
                    Description = "Id организации (GUID) из GET /api/tenants/mine",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String }
                });
                return Task.CompletedTask;
            });
        });

        return builder;
    }

    public static WebApplication MapHelpDeskApiDocs(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment()) return app;

        app.MapOpenApi();   // спецификация: /openapi/v1.json
        app.MapScalarApiReference(o => o
            .WithTitle("HelpDesk API")
            .AddPreferredSecuritySchemes("OAuth2")
            .AddPasswordFlow("OAuth2", flow =>
            {
                flow.ClientId = "helpdesk-dev";
                flow.Username = "alice";       // предзаполнение: тестовые данные из realm
                flow.Password = "alice123";
                flow.SelectedScopes = ["openid"];
            }));

        return app;
    }

    private static bool RequiresTenantHeader(string path) =>
        path.StartsWith("api/", StringComparison.Ordinal)
        && path != "api/me"
        && path != "api/tenants"
        && !path.StartsWith("api/tenants/", StringComparison.Ordinal)
        && !path.EndsWith("/accept", StringComparison.Ordinal);
}