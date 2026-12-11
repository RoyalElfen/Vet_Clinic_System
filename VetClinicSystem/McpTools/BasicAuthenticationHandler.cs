using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetClinicSystem.Models;

namespace VetClinicSystem.McpTools;

public class BasicAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserClaimsPrincipalFactory<ApplicationUser> _claimsPrincipalFactory;

    public BasicAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        UserManager<ApplicationUser> userManager,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsPrincipalFactory)
        : base(options, logger, encoder)
    {
        _userManager = userManager;
        _claimsPrincipalFactory = claimsPrincipalFactory;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // 1. Authorization: Basic <base64(email:password)> başlığı varsa doğrula
        if (Request.Headers.TryGetValue("Authorization", out var authHeaderValues))
        {
            if (AuthenticationHeaderValue.TryParse(authHeaderValues.ToString(), out var authHeader) &&
                string.Equals(authHeader.Scheme, "Basic", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(authHeader.Parameter))
            {
                string decodedCredentials;
                try
                {
                    var credentialBytes = Convert.FromBase64String(authHeader.Parameter);
                    decodedCredentials = Encoding.UTF8.GetString(credentialBytes);
                }
                catch (FormatException)
                {
                    return AuthenticateResult.Fail("Geçersiz Base64 kimlik bilgisi.");
                }

                var separatorIndex = decodedCredentials.IndexOf(':');
                if (separatorIndex <= 0)
                {
                    return AuthenticateResult.Fail("Geçersiz Basic kimlik bilgisi formatı.");
                }

                var email = decodedCredentials.Substring(0, separatorIndex).Trim();
                var password = decodedCredentials.Substring(separatorIndex + 1);

                var user = await _userManager.FindByEmailAsync(email);
                if (user == null || !await _userManager.CheckPasswordAsync(user, password))
                {
                    return AuthenticateResult.Fail("E-posta veya şifre hatalı.");
                }

                var principal = await _claimsPrincipalFactory.CreateAsync(user);
                var ticket = new AuthenticationTicket(principal, Scheme.Name);
                return AuthenticateResult.Success(ticket);
            }
        }

        // 2. Basic başlığı yoksa mevcut tarayıcı Identity Cookie oturumunu kontrol et
        var cookieResult = await Context.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        if (cookieResult.Succeeded && cookieResult.Principal != null)
        {
            var ticket = new AuthenticationTicket(cookieResult.Principal, Scheme.Name);
            return AuthenticateResult.Success(ticket);
        }

        return AuthenticateResult.NoResult();
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Basic realm=\"VetClinicSystem MCP\"";
        return Task.CompletedTask;
    }
}
