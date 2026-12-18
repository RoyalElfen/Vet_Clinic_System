using System.Security.Claims;
using HasreVet.Modeller;
using Microsoft.AspNetCore.Identity;
using System.Text.Json.Serialization;

namespace HasreVet.Mcp;

public static class McpUcNoktalari
{
    // Güvenlik damgası kullanıcı silinmesini ve parola değişikliğini yakalar.
    // Rol değişikliği damgayı değiştirmediği için roller ayrıca karşılaştırılır.
    private static async Task<bool> TokenGuncelMiAsync(HttpContext httpBaglami)
    {
        var oturumYoneticisi = httpBaglami.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
        var kullanici = await oturumYoneticisi.ValidateSecurityStampAsync(httpBaglami.User);
        if (kullanici is null) return false;
        var roller = await oturumYoneticisi.UserManager.GetRolesAsync(kullanici);
        return httpBaglami.User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToHashSet().SetEquals(roller);
    }

    public static void HasreVetMcpUcNoktasiniEsle(this IEndpointRouteBuilder ucNoktalari)
    {
        // MCP: E-posta ve şifreyle kısa ömürlü Bearer token verilir. Araçlar, bu token'daki kullanıcının yetkisiyle çalışır.
        ucNoktalari.MapPost("/mcp-auth/token", async (McpGirisIstegi istek,
            UserManager<ApplicationUser> kullanicilar, SignInManager<ApplicationUser> oturumYoneticisi) =>
        {
            if (string.IsNullOrWhiteSpace(istek.Eposta) || istek.Eposta.Length > 256 ||
                string.IsNullOrEmpty(istek.Sifre) || istek.Sifre.Length > 256)
                return Results.BadRequest();

            var kullanici = await kullanicilar.FindByEmailAsync(istek.Eposta);
            // Bu uç ikinci faktör akışı sunmaz; etkinse yalnız parola ile token verilmez.
            if (kullanici is null || await kullanicilar.GetTwoFactorEnabledAsync(kullanici)) return Results.Unauthorized();
            var sonuc = await oturumYoneticisi.CheckPasswordSignInAsync(kullanici, istek.Sifre, lockoutOnFailure: true);
            if (!sonuc.Succeeded) return Results.Unauthorized();
            var kimlik = await oturumYoneticisi.CreateUserPrincipalAsync(kullanici);
            return Results.SignIn(kimlik, authenticationScheme: IdentityConstants.BearerScheme);
        });

        var mcpIstemcisi = ucNoktalari.MapMcp(HasreVetMcpAraclari.Yol);
        mcpIstemcisi.RequireAuthorization(HasreVetMcpAraclari.YetkiKurali());
        // Yetkilendirmeden sonra, araçlar çalışmadan önce token güncel kullanıcıyla karşılaştırılır.
        mcpIstemcisi.Add(olusturucu =>
        {
            var sonraki = olusturucu.RequestDelegate!;
            olusturucu.RequestDelegate = async httpBaglami =>
            {
                if (!await TokenGuncelMiAsync(httpBaglami))
                {
                    httpBaglami.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    httpBaglami.Response.Headers.WWWAuthenticate = "Bearer error=\"invalid_token\"";
                    return;
                }
                await sonraki(httpBaglami);
            };
        });
    }
}

public record McpGirisIstegi([property: JsonPropertyName("email")] string? Eposta, [property: JsonPropertyName("password")] string? Sifre);
