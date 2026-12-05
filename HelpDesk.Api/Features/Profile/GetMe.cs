using System.Security.Claims;
using HelpDesk.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace HelpDesk.Api.Features.Profile;

public record MeResponse(string? Id, string? Username, string? Email, string? Name);

public static class GetMeEndpoint
{
    [Tags("Профиль")]
    [EndpointSummary("Текущий пользователь")]
    [Authorize]
    [WolverineGet("/api/me")]
    public static Result<MeResponse> Get(ClaimsPrincipal user) =>
        Result<MeResponse>.Ok(new MeResponse(
            user.FindFirstValue("sub"),
            user.FindFirstValue("preferred_username"),
            user.FindFirstValue("email"),
            user.FindFirstValue("name")));
}