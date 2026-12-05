using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Infrastructure;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

public record CreateTenant(string Name, string Slug);
public record TenantCreated(Guid Id, string Slug, string Name);

public class CreateTenantValidator : AbstractValidator<CreateTenant>
{
    public CreateTenantValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Slug)
            .NotEmpty()
            .Length(3, 30)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$")
            .WithMessage("Только строчные латинские буквы, цифры и дефисы между ними");
    }
}

public static class CreateTenantEndpoint
{
    [Tags("Организации")]
    [EndpointSummary("Создать организацию")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Create)]
    [WolverinePost("/api/tenants")]
    public static async Task<Result<TenantCreated>> Post(CreateTenant cmd, ClaimsPrincipal user, 
        IDocumentSession session, CancellationToken ct)
    {
        var userId = user.FindFirstValue("sub")!;
        var tenantId = Guid.CreateVersion7();

        session.Insert(new TenantSlug(cmd.Slug, tenantId));   // занятый slug даст исключение
        session.Insert(new Tenant(tenantId, cmd.Slug, cmd.Name, DateTimeOffset.UtcNow));
        session.Store(new Membership(Membership.KeyFor(tenantId, userId), userId, tenantId, Roles.Admin, user.DisplayName()));

        try
        {
            await session.SaveChangesAsync(ct);   // всё в одной транзакции
        }
        catch (DocumentAlreadyExistsException)
        {
            return Result<TenantCreated>.Conflict($"Slug '{cmd.Slug}' уже занят");
        }

        return Result<TenantCreated>.Created(new TenantCreated(tenantId, cmd.Slug, cmd.Name));
    }
}