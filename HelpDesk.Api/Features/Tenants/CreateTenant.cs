using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using JasperFx;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

public record CreateTenant(string Name, string Slug);
public record TenantCreated(string Id, string Name);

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
    [Authorize]
    [WolverinePost("/api/tenants")]
    public static async Task<Result<TenantCreated>> Post(
        CreateTenant cmd, ClaimsPrincipal user, IDocumentSession session)
    {
        var userId = user.FindFirstValue("sub")!;

        session.Insert(new Tenant(cmd.Slug, cmd.Name, DateTimeOffset.UtcNow));
        session.Store(new Membership($"{cmd.Slug}:{userId}", userId, cmd.Slug, Roles.Admin));

        try
        {
            await session.SaveChangesAsync();
        }
        catch (DocumentAlreadyExistsException)
        {
            return Result<TenantCreated>.Conflict($"Организация '{cmd.Slug}' уже существует");
        }

        return Result<TenantCreated>.Created(new TenantCreated(cmd.Slug, cmd.Name));
    }
}