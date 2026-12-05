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
        // Формат ошибок валидации как у Result<T>. Регистрируем раньше Wolverine: его собственная
        // регистрация идёт через TryAdd и уступает этой
        builder.Services.AddSingleton(typeof(IProblemDetailSource<>), typeof(ResultProblemDetailSource<>));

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
            opts.UseFluentValidationProblemDetailMiddleware();         // ошибки валидации -> 400 (формат см. ResultProblemDetailSource)
            opts.UseNewtonsoftJsonForSerialization(JsonDefaults.Apply);
        });
        return app;
    }
}