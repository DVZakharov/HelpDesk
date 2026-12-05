using HelpDesk.Api.Features.Comments;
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
        builder.AddNpgsqlDataSource("helpdesk");

        builder.Services.AddMarten(opts =>
            {
                opts.DatabaseSchemaName = "helpdesk";
                opts.UseNewtonsoftForSerialization();

                opts.Events.TenancyStyle = TenancyStyle.Conjoined;
                opts.Policies.AllDocumentsAreMultiTenanted();

                opts.Projections.Snapshot<Ticket>(SnapshotLifecycle.Inline);
                opts.Projections.Add<CommentProjection>(ProjectionLifecycle.Inline);   // документы комментариев из событий

                opts.Schema.For<Ticket>().FullTextIndex(
                    index => index.RegConfig = "russian",
                    t => t.Subject,
                    t => t.Description);

                opts.Schema.For<Tenant>().SingleTenanted();
                opts.Schema.For<TenantSlug>().SingleTenanted();
                opts.Schema.For<Membership>().SingleTenanted();
                opts.Schema.For<Invitation>().SingleTenanted();
                opts.Schema.For<InvitationUse>().SingleTenanted();
            })
            .UseLightweightSessions()
            .UseNpgsqlDataSource()
            .IntegrateWithWolverine();

        return builder;
    }
}