using HasreVet.Data;
using HasreVet.Modeller;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

public class HesapServisi(ApplicationDbContext veriBaglami, UserManager<ApplicationUser> kullaniciYoneticisi)
{
    // Hesap silinemiyorsa nedenini, silinebiliyorsa null döndürür.
    public async Task<string?> SilmeEngelNedeniniGetirAsync(ApplicationUser kullanici)
    {
        if (await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Yonetici))
        {
            return "Yönetici hesapları silinemez.";
        }

        if (await veriBaglami.Veterinerler.AnyAsync(veteriner => veteriner.KullaniciId == kullanici.Id))
        {
            return "Hesabınıza bağlı bir veteriner kaydı ve randevu geçmişi bulunabileceği için hesabınız silinemez. Lütfen klinik yönetimiyle iletişime geçin.";
        }

        if (await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.SahipId == kullanici.Id))
        {
            return "Hesabınıza kayıtlı evcil hayvanlar bulunduğu için hesabınız silinemez. Sağlık ve randevu geçmişinin korunması gerekir; lütfen klinikle iletişime geçin.";
        }

        return null;
    }
}
