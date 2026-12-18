using HasreVet.Modeller;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Data;

// Yalnızca geliştirme ortamı için hayali örnek veriler. Her bölüm sadece tablo boşsa eklenir.
public static class DemoVeri
{
    public static async Task BaslatAsync(IServiceProvider hizmetler)
    {
        var veriBaglami = hizmetler.GetRequiredService<ApplicationDbContext>();

        if (!await veriBaglami.Klinikler.AnyAsync())
        {
            var klinik = new Klinik
            {
                Ad = "Hasre Vet Veteriner Kliniği",
                Adres = "Örnek Mahallesi, Papatya Sokak No: 1, Serdivan / Sakarya",
                Telefon = "0264 000 00 00"
            };

            foreach (var gun in Enum.GetValues<DayOfWeek>())
            {
                var kapali = gun == DayOfWeek.Sunday;
                klinik.CalismaSaatleri.Add(new KlinikCalismaSaati
                {
                    Gun = gun,
                    KapaliMi = kapali,
                    AcilisSaati = kapali ? null : new TimeOnly(9, 0),
                    KapanisSaati = kapali ? null : new TimeOnly(gun == DayOfWeek.Saturday ? 16 : 19, 0)
                });
            }

            veriBaglami.Klinikler.Add(klinik);
        }

        if (!await veriBaglami.KlinikHizmetleri.AnyAsync())
        {
            veriBaglami.KlinikHizmetleri.AddRange(
                HizmetOlustur("Genel Muayene", "Dostunuzun genel sağlık durumunun ayrıntılı kontrolü.", 30, 600),
                HizmetOlustur("Aşılama", "Yaşa ve türe uygun aşı planı ve uygulaması.", 15, 450),
                HizmetOlustur("Cerrahi", "Kısırlaştırma ve yumuşak doku operasyonları.", 90, 4500),
                HizmetOlustur("Diş Sağlığı", "Diş taşı temizliği ve ağız sağlığı kontrolü.", 45, 1500),
                HizmetOlustur("Tıraş ve Bakım", "Tüy kesimi, banyo ve tırnak bakımı.", 60, 800),
                HizmetOlustur("Laboratuvar Testleri", "Kan ve idrar tahlilleriyle erken teşhis.", 20, 900));
        }

        await veriBaglami.SaveChangesAsync();

        // Her hekim ayrı kontrol edilir: seed yarıda kesilirse tekrar çalıştırmada eksikler tamamlanır.
        await VeterinerEkleAsync(hizmetler, "Defne", "Aksoy", "vet-1", ["İç Hastalıkları", "Aşı ve Koruyucu Hekimlik"]);
        await VeterinerEkleAsync(hizmetler, "Kerem", "Yalın", "vet-2", ["Cerrahi", "Ortopedi"]);
        await VeterinerEkleAsync(hizmetler, "Ece", "Durmaz", "vet-3", ["Diş Sağlığı", "Dermatoloji"]);
    }

    private static KlinikHizmeti HizmetOlustur(string ad, string aciklama, int dakika, decimal ucret) =>
        new() { Ad = ad, Aciklama = aciklama, SureDakika = dakika, Ucret = ucret };

    private static async Task VeterinerEkleAsync(IServiceProvider hizmetler, string ad, string soyad,
        string fotograf, string[] uzmanlikAdlari)
    {
        var veriBaglami = hizmetler.GetRequiredService<ApplicationDbContext>();
        var kullaniciYoneticisi = hizmetler.GetRequiredService<UserManager<ApplicationUser>>();

        var eposta = $"{fotograf}@hasrevet.example";
        var kullanici = await kullaniciYoneticisi.FindByEmailAsync(eposta);
        if (kullanici is null)
        {
            // Parolasız hesap: bu örnek hekimlerle giriş yapılamaz.
            kullanici = new ApplicationUser { UserName = eposta, Email = eposta, Ad = ad, Soyad = soyad };
            var sonuc = await kullaniciYoneticisi.CreateAsync(kullanici);
            if (sonuc.Succeeded)
            {
                sonuc = await kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Veteriner);
            }

            if (!sonuc.Succeeded)
            {
                throw new InvalidOperationException(string.Join(" ", sonuc.Errors.Select(e => e.Description)));
            }
        }
        else if (!await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Veteriner))
        {
            // Yalnız parolasız ve rolsüz örnek hesabın eksik rolünü onar.
            if (await kullaniciYoneticisi.HasPasswordAsync(kullanici) ||
                (await kullaniciYoneticisi.GetRolesAsync(kullanici)).Count != 0) return;
            var rolSonucu = await kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Veteriner);
            if (!rolSonucu.Succeeded)
            {
                throw new InvalidOperationException(string.Join(" ", rolSonucu.Errors.Select(e => e.Description)));
            }
        }

        if (await veriBaglami.Veterinerler.AnyAsync(veteriner => veteriner.KullaniciId == kullanici.Id))
        {
            return;
        }

        var veteriner = new Veteriner { KullaniciId = kullanici.Id, FotografYolu = $"/img/vets/{fotograf}.jpg" };
        foreach (var uzmanlikAdi in uzmanlikAdlari)
        {
            veteriner.Uzmanliklar.Add(await veriBaglami.Uzmanliklar.FirstOrDefaultAsync(uzmanlik => uzmanlik.Ad == uzmanlikAdi)
                ?? new Uzmanlik { Ad = uzmanlikAdi });
        }

        veriBaglami.Veterinerler.Add(veteriner);
        await veriBaglami.SaveChangesAsync();
    }
}
