using System.Security.Claims;

namespace HasreVet.Modeller;

public static class Roller
{
    public const string Yonetici = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Üye";

    // Oturum açan kullanıcının rolüne uygun panel controller adı.
    public static string PanelAdiniGetir(ClaimsPrincipal kullanici) =>
        kullanici.IsInRole(Yonetici) ? "Admin" : kullanici.IsInRole(Veteriner) ? "Veterinarian" : "Member";
}
