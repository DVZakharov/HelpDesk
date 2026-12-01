using HelpDesk.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace HelpDesk.Api.Infrastructure;

public class ResultAuthorizationHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(
        RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        // Стандартный обработчик выставит статус и заголовки (например WWW-Authenticate)
        await _default.HandleAsync(next, context, policy, result);

        if (result.Forbidden)
            await Result<object>.Forbidden("Недостаточно прав или неверный заголовок X-Tenant-Id").ExecuteAsync(context);
        else if (result.Challenged)
            await Result<object>.Unauthorized("Требуется вход").ExecuteAsync(context);
    }
}