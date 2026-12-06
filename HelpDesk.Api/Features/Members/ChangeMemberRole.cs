using System.Security.Claims;
using FluentValidation;
using HelpDesk.Api.Common;
using HelpDesk.Api.Features.Notifications;
using HelpDesk.Api.Features.Realtime;
using HelpDesk.Api.Features.Tenants;
using HelpDesk.Api.Infrastructure;
using Marten;
using Microsoft.AspNetCore.Authorization;
using Wolverine;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Members;

public record ChangeMemberRole(string Role);

public class ChangeMemberRoleValidator : AbstractValidator<ChangeMemberRole>
{
    public ChangeMemberRoleValidator() =>
        RuleFor(x => x.Role)
            .Must(r => r is Roles.Admin or Roles.Agent or Roles.Client)
            .WithMessage("Роль должна быть admin, agent или client");
}

public static class ChangeMemberRoleEndpoint
{
    [Tags("Участники")]
    [EndpointSummary("Изменить роль участника (только администратор)")]
    [Authorize(Policy = AuthPolicies.TenantAdmin)]
    [WolverinePut("/api/members/{userId}/role")]
    public static async Task<Result<MemberDto>> Put(
        string userId, ChangeMemberRole cmd, ClaimsPrincipal user, HttpContext http,
        IDocumentSession session, IMessageBus bus, CancellationToken ct)
    {
        var tenantId = Guid.Parse(http.TenantId());
        var me = user.FindFirstValue("sub")!;

        var membership = await session.LoadAsync<Membership>(Membership.KeyFor(tenantId, userId), ct);
        if (membership is null || membership.TenantId != tenantId)
            return Result<MemberDto>.NotFound("Участник не найден");

        if (membership.Role == cmd.Role)
            return Result<MemberDto>.Ok(MemberRules.ToDto(membership));

        if (membership.Role == Roles.Admin && await MemberRules.IsLastAdminAsync(session, tenantId, userId, ct))
            return Result<MemberDto>.Conflict("Нельзя забрать права у единственного администратора");

        var updated = membership with { Role = cmd.Role };
        session.Store(updated);

        // Понижение до клиента лишает доступа к служебным данным: тикеты, уведомления
        if (membership.Role != Roles.Client && cmd.Role == Roles.Client)
        {
            await MemberRules.RevokeStaffAccessAsync(session, userId, me, removed: false, ct);
        }

        var notes = NotificationRules.ForRole(userId, cmd.Role, me);
        session.StoreObjects(notes);

        // Через outbox: после коммита подписки пользователя пересоберутся, а клиент перезайдёт уже с новой ролью
        await bus.PublishNotificationsAsync(tenantId, notes);
        await bus.PublishAsync(new MembershipChanged(tenantId, userId, Removed: false));

        await session.SaveChangesAsync(ct);

        if (await MemberRules.RestoreIfNoAdminAsync(session, tenantId, membership, ct))
            return Result<MemberDto>.Conflict("Нельзя забрать права у единственного администратора");

        return Result<MemberDto>.Ok(MemberRules.ToDto(updated));
    }
}