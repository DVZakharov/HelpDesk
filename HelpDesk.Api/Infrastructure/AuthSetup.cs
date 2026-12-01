using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace HelpDesk.Api.Infrastructure;

public static class AuthSetup
{
    public static WebApplicationBuilder AddHelpDeskAuth(this WebApplicationBuilder builder)
    {
        builder.Services.AddAuthentication()
            .AddKeycloakJwtBearer(serviceName: "keycloak", realm: "helpdesk", options =>
            {
                options.Audience = "helpdesk-api";
                options.MapInboundClaims = false;   // оставляем имена claims как в токене (sub, email...)
                if (builder.Environment.IsDevelopment())
                {
                    options.RequireHttpsMetadata = false;
                }
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = ctx =>
                    {
                        var token = ctx.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(token) && ctx.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            ctx.Token = token;
                        }
                        return Task.CompletedTask;
                    }
                };
            });

        // Политики tenant-member / tenant-staff / tenant-admin (заодно регистрирует AddAuthorization)
        builder.Services.AddTenantAuthorization();
        builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ResultAuthorizationHandler>();

        return builder;
    }
}