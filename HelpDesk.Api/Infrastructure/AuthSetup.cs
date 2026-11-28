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
            });

        // Политики tenant-member / tenant-staff / tenant-admin (заодно регистрирует AddAuthorization)
        builder.Services.AddTenantAuthorization();

        return builder;
    }
}