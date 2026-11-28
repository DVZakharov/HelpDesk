using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Features.Tickets;
using JasperFx.Events.Projections;
using JasperFx.MultiTenancy;
using Marten;
using Marten.Newtonsoft;
using Wolverine.Marten;

namespace HelpDesk.Api.Infrastructure;

public static class DataSetup
{
    public static WebApplicationBuilder AddHelpDeskData(this WebApplicationBuilder builder)
    {
        // Подключение к Postgres от Aspire (имя ресурса в AppHost: "helpdesk")
        builder.AddNpgsqlDataSource("helpdesk");

        builder.Services.AddMarten(opts =>
            {
                opts.DatabaseSchemaName = "helpdesk";
                opts.UseNewtonsoftForSerialization();

                // Одна база, колонка tenant_id: события и документы привязаны к тенанту
                opts.Events.TenancyStyle = TenancyStyle.Conjoined;
                opts.Policies.AllDocumentsAreMultiTenanted();

                // Снимок тикета обновляется в той же транзакции, что и событие
                opts.Projections.Snapshot<Ticket>(SnapshotLifecycle.Inline);

                // Глобальные документы (не привязаны к тенанту)
                opts.Schema.For<Tenant>().SingleTenanted();
                opts.Schema.For<TenantSlug>().SingleTenanted();
                opts.Schema.For<Membership>().SingleTenanted();
                opts.Schema.For<Invitation>().SingleTenanted();   // если шаг 5c ещё не внесён, закомментируй
            })
            .UseLightweightSessions()
            .UseNpgsqlDataSource()
            .IntegrateWithWolverine();

        return builder;
    }
}