using System.Security.Claims;
using Helpdesk.Api.Common;
using Microsoft.AspNetCore.Authorization;
using Wolverine.Http;

namespace Helpdesk.Api;

public record MeResponse(string? Id, string? Username, string? Email, string? Name);

public static class MeEndpoint
{
    [Authorize]
    [WolverineGet("/api/me")]
    public static Result<MeResponse> Get(ClaimsPrincipal user) =>
        Result<MeResponse>.Ok(new MeResponse(
            user.FindFirstValue("sub"),
            user.FindFirstValue("preferred_username"),
            user.FindFirstValue("email"),
            user.FindFirstValue("name")));
}