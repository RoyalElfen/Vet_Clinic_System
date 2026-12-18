using HasreVet.Modeller;
using Microsoft.AspNetCore.Identity;

namespace HasreVet.Data;

public static class BaslangicVerisi
{
    public static async Task BaslatAsync(IServiceProvider hizmetler, IConfiguration yapilandirma, bool gelistirmeOrtamiMi)
    {
        var rolYoneticisi = hizmetler.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in new[] { Roller.Yonetici, Roller.Veteriner, Roller.Uye })
        {
            if (!await rolYoneticisi.RoleExistsAsync(rol))
            {
                Kontrol(await rolYoneticisi.CreateAsync(new IdentityRole(rol)));
            }
        }

        var ogrenciNumarasi = yapilandirma["Seed:StudentNumber"];
        var sifre = yapilandirma["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(ogrenciNumarasi) || string.IsNullOrWhiteSpace(sifre))
        {
            hizmetler.GetRequiredService<ILogger<ApplicationDbContext>>()
                .LogWarning("Admin hesabı oluşturulmadı: Seed:StudentNumber veya Seed:AdminPassword tanımlı değil.");
            return;
        }

        var kullaniciYoneticisi = hizmetler.GetRequiredService<UserManager<ApplicationUser>>();
        var eposta = $"{ogrenciNumarasi}@sakarya.edu.tr";
        var yonetici = await kullaniciYoneticisi.FindByEmailAsync(eposta);

        // E-posta eşleşmesi mevcut bir hesabı yönetici yapmak için yeterli değildir.
        if (yonetici is not null)
        {
            if (!await kullaniciYoneticisi.IsInRoleAsync(yonetici, Roller.Yonetici))
                hizmetler.GetRequiredService<ILogger<ApplicationDbContext>>()
                    .LogWarning("Yönetici e-postası başka bir hesaba ait. Mevcut hesabın rolü değiştirilmedi.");
            return;
        }

        yonetici = new ApplicationUser
        {
            UserName = eposta,
            Email = eposta,
            EmailConfirmed = true,
            Ad = "Sistem",
            Soyad = "Yöneticisi"
        };

        if (gelistirmeOrtamiMi)
        {
            // Ödev gereği kısa parola: parola kuralları yalnızca bu geliştirme hesabı için atlanır.
            yonetici.PasswordHash = kullaniciYoneticisi.PasswordHasher.HashPassword(yonetici, sifre);
            Kontrol(await kullaniciYoneticisi.CreateAsync(yonetici));
        }
        else
        {
            // Canlı ortamda parola kuralları geçerlidir.
            Kontrol(await kullaniciYoneticisi.CreateAsync(yonetici, sifre));
        }
        Kontrol(await kullaniciYoneticisi.AddToRoleAsync(yonetici, Roller.Yonetici));
    }

    private static void Kontrol(IdentityResult sonuc)
    {
        if (!sonuc.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", sonuc.Errors.Select(e => e.Description)));
        }
    }
}
