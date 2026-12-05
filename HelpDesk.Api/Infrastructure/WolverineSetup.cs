using FluentValidation;
using HelpDesk.Api.Common;
using Wolverine;
using Wolverine.Http;
using Wolverine.Http.FluentValidation;
using Wolverine.Http.Newtonsoft;

namespace HelpDesk.Api.Infrastructure;

public static class WolverineSetup
{
    public static WebApplicationBuilder AddHelpDeskWolverine(this WebApplicationBuilder builder)
    {
        builder.Host.UseWolverine(opts =>
        {
            // Отложенные сообщения (очистка неподтверждённых вложений) хранятся в базе и переживают перезапуск
            opts.Policies.UseDurableLocalQueues();
        });
        builder.Services.AddWolverineHttp();
        builder.Services.AddValidatorsFromAssemblyContaining<Program>();
        return builder;
    }

    public static WebApplication MapHelpDeskEndpoints(this WebApplication app)
    {
        app.MapWolverineEndpoints(opts =>
        {
            opts.TenantId.IsRequestHeaderValue(TenantAccess.Header);   // тенант из заголовка X-Tenant-Id
            opts.UseFluentValidationProblemDetailMiddleware();         // ошибки валидации -> 400 ProblemDetails
            opts.UseNewtonsoftJsonForSerialization(JsonDefaults.Apply);
        });
        return app;
    }
}