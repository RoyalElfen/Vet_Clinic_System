using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

// Kaydet/sil metotları hata mesajı döndürür; null ise işlem başarılıdır.
public class HizmetKatalogServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public async Task<SayfalamaListesi<KlinikHizmeti>> SayfaGetirAsync(string? arama, int sayfa)
    {
        var ogeler = await veriBaglami.KlinikHizmetleri.AsNoTracking().OrderBy(klinikHizmeti => klinikHizmeti.Id).ToListAsync();
        return SayfalamaListesi<KlinikHizmeti>.Olustur(ogeler, arama, sayfa, klinikHizmeti => $"{klinikHizmeti.Ad} {klinikHizmeti.Aciklama}");
    }

    public async Task<HizmetFormModeli?> FormGetirAsync(int id)
    {
        var klinikHizmeti = await veriBaglami.KlinikHizmetleri.FindAsync(id);
        return klinikHizmeti is null ? null : new HizmetFormModeli
        {
            Id = klinikHizmeti.Id,
            Ad = klinikHizmeti.Ad,
            Aciklama = klinikHizmeti.Aciklama,
            SureDakika = klinikHizmeti.SureDakika,
            Ucret = klinikHizmeti.Ucret
        };
    }

    public async Task<string?> KaydetAsync(HizmetFormModeli model)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        if (string.IsNullOrWhiteSpace(model.Ad) || model.Ad.Trim().Length > 100)
        {
            return "Hizmet adı zorunludur ve en fazla 100 karakter olabilir.";
        }

        if (model.SureDakika is null or < 5 or > 480)
        {
            return "Süre 5 ile 480 dakika arasında olmalıdır.";
        }

        if (model.Ucret is null or < 0m or > 1000000m)
        {
            return "Ücret 0 ile 1.000.000 arasında olmalıdır.";
        }

        var tumu = await veriBaglami.KlinikHizmetleri.ToListAsync();
        if (tumu.Any(klinikHizmeti => klinikHizmeti.Id != model.Id && SayfalamaListesi<KlinikHizmeti>.AyniAdMi(klinikHizmeti.Ad, model.Ad)))
        {
            return "Bu adla kayıtlı bir hizmet zaten var.";
        }

        var hizmet = model.Id == 0 ? new KlinikHizmeti() : tumu.FirstOrDefault(klinikHizmeti => klinikHizmeti.Id == model.Id);
        if (hizmet is null)
        {
            return "Hizmet bulunamadı.";
        }

        hizmet.Ad = model.Ad.Trim();
        hizmet.Aciklama = model.Aciklama?.Trim();
        hizmet.SureDakika = model.SureDakika!.Value;
        hizmet.Ucret = model.Ucret!.Value;

        if (model.Id == 0)
        {
            veriBaglami.KlinikHizmetleri.Add(hizmet);
        }

        await veriBaglami.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SilAsync(int id)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        var hizmet = await veriBaglami.KlinikHizmetleri.FindAsync(id);
        if (hizmet is null)
        {
            return "Hizmet bulunamadı.";
        }

        if (await veriBaglami.Randevular.AnyAsync(randevu => randevu.KlinikHizmetiId == id))
        {
            return "Bu hizmete ait randevu geçmişi bulunduğu için hizmet silinemez.";
        }

        veriBaglami.KlinikHizmetleri.Remove(hizmet);
        await veriBaglami.SaveChangesAsync();
        return null;
    }
}
