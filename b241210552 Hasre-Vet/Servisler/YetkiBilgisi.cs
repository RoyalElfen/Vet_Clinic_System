using System.Security.Claims;

namespace HasreVet.Servisler;

// MVC, API ve MCP aynı servisleri çağırdığı için yazma yetkisi serviste de denetlenir.
public class YetkiBilgisi(IHttpContextAccessor erisimci)
{
    public const string YetkiMesaji = "Bu işlem için yönetici yetkisi gereklidir.";

    private ClaimsPrincipal? Kullanici => erisimci.HttpContext?.User is { Identity.IsAuthenticated: true } kullanici ? kullanici : null;

    public bool YoneticiMi => Kullanici?.IsInRole(Modeller.Roller.Yonetici) == true;
    public bool UyeMi => Kullanici?.IsInRole(Modeller.Roller.Uye) == true;
    public bool VeterinerMi => Kullanici?.IsInRole(Modeller.Roller.Veteriner) == true;

    // Oturum açan kullanıcının Identity Id değeri.
    public string? KullaniciId => Kullanici?.FindFirstValue(ClaimTypes.NameIdentifier);

    // Yetki yoksa hata mesajı, varsa null döner.
    public string? Kontrol() => YoneticiMi ? null : YetkiMesaji;
}
