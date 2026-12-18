using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HasreVet.Tests;

// Yalnızca TestServer içinde kayıtlıdır; üretim projesine derlenmez.
public sealed class ApiTestKimlikDogrulamaIslemcisi(
    IOptionsMonitor<AuthenticationSchemeOptions> secenekler, ILoggerFactory kayitci, UrlEncoder kodlayici)
    : AuthenticationHandler<AuthenticationSchemeOptions>(secenekler, kayitci, kodlayici)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var kullaniciId = Request.Headers["Test-User"].ToString();
        var rol = Request.Headers["Test-Role"].ToString();
        if (string.IsNullOrEmpty(kullaniciId)) return Task.FromResult(AuthenticateResult.NoResult());
        var kimlikBilgisi = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, kullaniciId),
            new Claim(ClaimTypes.Role, rol)
        ], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(kimlikBilgisi), Scheme.Name)));
    }
}
