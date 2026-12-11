using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Tickets;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Tenants;

/// <summary>Настройки организации. <paramref name="Defaults"/> нужны интерфейсу для кнопки «Сбросить».</summary>
public record TenantSettings(string Name, string Slug, SlaPolicy Sla, bool IsDefaultSla, SlaPolicy Defaults);

public record UpdateTenantSettings(string Name, SlaPolicy Sla);

public class UpdateTenantSettingsValidator : AbstractValidator<UpdateTenantSettings>
{
    public UpdateTenantSettingsValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Sla).NotNull().SetValidator(new SlaPolicyValidator()!);
    }
}

// Вложенные валидаторы internal: AddValidatorsFromAssembly регистрирует в контейнере только публичные,
// а SlaRuleValidator требует параметр конструктора, который контейнер не умеет подставлять
internal sealed class SlaPolicyValidator : AbstractValidator<SlaPolicy>
{
    public SlaPolicyValidator()
    {
        RuleFor(x => x.Urgent).NotNull().SetValidator(new SlaRuleValidator("Срочный")!);
        RuleFor(x => x.High).NotNull().SetValidator(new SlaRuleValidator("Высокий")!);
        RuleFor(x => x.Normal).NotNull().SetValidator(new SlaRuleValidator("Обычный")!);
        RuleFor(x => x.Low).NotNull().SetValidator(new SlaRuleValidator("Низкий")!);
        RuleFor(x => x.Hours).NotNull().SetValidator(new WorkingHoursValidator()!);
    }
}

internal sealed class SlaRuleValidator : AbstractValidator<SlaRule>
{
    public const int MaxHours = 720;

    public SlaRuleValidator(string priority)
    {
        RuleFor(x => x.FirstResponseHours).InclusiveBetween(1, MaxHours)
            .WithMessage($"{priority}: срок первого ответа от 1 до {MaxHours} часов");
        RuleFor(x => x.ResolutionHours).InclusiveBetween(1, MaxHours)
            .WithMessage($"{priority}: срок решения от 1 до {MaxHours} часов");
        RuleFor(x => x)
            .Must(r => r.ResolutionHours >= r.FirstResponseHours)
            .WithMessage($"{priority}: срок решения не может быть меньше срока первого ответа");
    }
}

internal sealed class WorkingHoursValidator : AbstractValidator<WorkingHours>
{
    public WorkingHoursValidator()
    {
        RuleFor(x => x.TimeZone).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Days).NotNull();

        When(x => x.Enabled, () =>
        {
            RuleFor(x => x.TimeZone)
                .Must(id => WorkingClock.TryFindZone(id, out _))
                .WithMessage("Неизвестный часовой пояс");
            RuleFor(x => x.Days)
                .Must(d => d is { Length: > 0 and <= 7 } && d.All(v => v is >= 1 and <= 7) && d.Distinct().Count() == d.Length)
                .WithMessage("Выберите рабочие дни недели");
            RuleFor(x => x.StartMinute).InclusiveBetween(0, 1439).WithMessage("Некорректное время начала");
            RuleFor(x => x.EndMinute).InclusiveBetween(1, 1440).WithMessage("Некорректное время окончания");
            RuleFor(x => x)
                .Must(h => h.EndMinute - h.StartMinute >= 60)
                .WithMessage("Рабочий день должен длиться не меньше часа");
        });
    }
}

public static class TenantSettingsEndpoints
{
    [Tags("Организации")]
    [EndpointSummary("Настройки организации: название, сроки SLA и рабочее время (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [WolverineGet("/api/tenant/settings")]
    public static async Task<Result<TenantSettings>> Get(HttpContext http, IQuerySession session, CancellationToken ct)
    {
        var tenant = await session.LoadAsync<Tenant>(Guid.Parse(http.TenantId()), ct);

        return tenant is null
            ? Result<TenantSettings>.NotFound("Организация не найдена")
            : Result<TenantSettings>.Ok(ToSettings(tenant));
    }

    [Tags("Организации")]
    [EndpointSummary("Изменить название, сроки SLA и рабочее время (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [EnableRateLimiting(RateLimitPolicies.Write)]
    [WolverinePut("/api/tenant/settings")]
    public static async Task<Result<TenantSettings>> Put(
        UpdateTenantSettings cmd, HttpContext http, IDocumentSession session, CancellationToken ct)
    {
        var tenant = await session.LoadAsync<Tenant>(Guid.Parse(http.TenantId()), ct);
        if (tenant is null) return Result<TenantSettings>.NotFound("Организация не найдена");

        var updated = tenant with { Name = cmd.Name.Trim(), Sla = cmd.Sla };
        session.Store(updated);
        await session.SaveChangesAsync(ct);

        return Result<TenantSettings>.Ok(ToSettings(updated));
    }

    private static TenantSettings ToSettings(Tenant t) =>
        new(t.Name, t.Slug, t.Sla ?? SlaPolicy.Default, t.Sla is null, SlaPolicy.Default);
}
