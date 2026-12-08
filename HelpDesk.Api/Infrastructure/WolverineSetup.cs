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
        builder.Services.AddSingleton(typeof(IProblemDetailSource<>), typeof(ResultProblemDetailSource<>));

        builder.Host.UseWolverine(opts =>
        {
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
            opts.TenantId.IsRequestHeaderValue(TenantAccess.Header);
            opts.UseFluentValidationProblemDetailMiddleware();
            opts.UseNewtonsoftJsonForSerialization(JsonDefaults.Apply);
        });
        return app;
    }
}