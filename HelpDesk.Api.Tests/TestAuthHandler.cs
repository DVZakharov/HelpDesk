using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HelpDesk.Api.Tests;

// Вместо токенов Keycloak: пользователя задаёт заголовок X-Test-User (это же его sub и имя).
// Всё остальное (членство в организации, роли, проверки доступа) работает по-настоящему
public class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Scheme = "Test";
    public const string UserHeader = "X-Test-User";
    public const string NameHeader = "X-Test-Name";   // необязательно: имя в токене, если оно должно отличаться от sub

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = Request.Headers[UserHeader].ToString();
        if (string.IsNullOrEmpty(user))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var name = Request.Headers[NameHeader].ToString();
        name = string.IsNullOrEmpty(name) ? user : Uri.UnescapeDataString(name);

        var identity = new ClaimsIdentity([new Claim("sub", user), new Claim("name", name)], Scheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
