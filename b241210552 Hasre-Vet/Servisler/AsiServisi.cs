using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

// Okuma: hayvanın sahibi, Admin veya hayvanın onaylanmış/tamamlanmış randevusu olan veteriner.
// Yazma: yalnızca Admin veya hayvanın onaylanmış/tamamlanmış randevusu olan veteriner (üye yazamaz).
public class AsiServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public const string YazmaYetkisiMesaji = "Aşı kayıtlarını yalnızca yetkili veteriner veya yönetici değiştirebilir.";
    public const string BulunamadiMesaji = "Aşı kaydı bulunamadı.";

    // Yönetim listesi de yazma ekranlarıyla aynı hasta kapsamını kullanır.
    private IQueryable<EvcilHayvan> YonetilebilirHayvanlar()
    {
        var evcilHayvanlar = veriBaglami.EvcilHayvanlar.AsNoTracking();
        if (yetki.KullaniciId is not { } kullaniciId)
            return evcilHayvanlar.Where(evcilHayvan => false);
        if (yetki.YoneticiMi)
            return evcilHayvanlar;
        if (!yetki.VeterinerMi)
            return evcilHayvanlar.Where(evcilHayvan => false);
        // Beklemedeki, reddedilmiş veya iptal edilmiş randevu tek başına yetki vermez.
        return evcilHayvanlar.Where(evcilHayvan => evcilHayvan.Randevular.Any(randevu => randevu.Veteriner!.KullaniciId == kullaniciId
            && (randevu.Durum == RandevuDurumu.Onaylandi || randevu.Durum == RandevuDurumu.Tamamlandi)));
    }

    public Task<List<EvcilHayvan>> HastalariGetirAsync() => YonetilebilirHayvanlar().OrderBy(evcilHayvan => evcilHayvan.Ad).ToListAsync();

    public Task<EvcilHayvan?> HastayiGetirAsync(int evcilHayvanId) => YonetilebilirHayvanlar().FirstOrDefaultAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId);

    private async Task<bool> OkuyabilirMiAsync(int evcilHayvanId)
    {
        if (yetki.KullaniciId is not { } kullaniciId)
        {
            return false;
        }

        if (yetki.YoneticiMi)
        {
            return await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId);
        }

        if (yetki.UyeMi && await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId && evcilHayvan.SahipId == kullaniciId))
        {
            return true;
        }

        return await YazabilirMiAsync(evcilHayvanId);
    }

    private Task<bool> YazabilirMiAsync(int evcilHayvanId) => YonetilebilirHayvanlar().AnyAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId);

    // Yetkisiz veya hayvan yoksa null döner.
    public async Task<AsiTakvimiGorunumModeli?> TakvimiGetirAsync(int evcilHayvanId)
    {
        if (!await OkuyabilirMiAsync(evcilHayvanId))
        {
            return null;
        }

        var tumu = await veriBaglami.AsiKayitlari.AsNoTracking().Where(asiKaydi => asiKaydi.EvcilHayvanId == evcilHayvanId).ToListAsync();
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        return new AsiTakvimiGorunumModeli
        {
            Gecmis = tumu.OrderByDescending(asiKaydi => asiKaydi.UygulamaTarihi).ThenByDescending(asiKaydi => asiKaydi.Id).ToList(),
            Yaklasanlar = tumu.Where(asiKaydi => asiKaydi.SonrakiDozTarihi >= bugun).OrderBy(asiKaydi => asiKaydi.SonrakiDozTarihi).ToList()
        };
    }

    // Filtreli aşı geçmişi (LINQ). Yetkisiz veya hayvan yoksa null döner; sıralama: en yeni uygulama önce.
    public static string? AramayiDogrula(int evcilHayvanId, string? ad, DateOnly? baslangic, DateOnly? bitis)
    {
        if (evcilHayvanId <= 0) return "Geçersiz evcil hayvan.";
        if (ad is { Length: > 100 }) return "Aşı adı en fazla 100 karakter olabilir.";
        if (baslangic > bitis) return "Başlangıç tarihi bitiş tarihinden sonra olamaz.";
        return null;
    }

    public async Task<List<AsiKaydi>?> AraAsync(int evcilHayvanId, string? ad, DateOnly? baslangic, DateOnly? bitis, bool yalnizcaYaklasanlar)
    {
        if (AramayiDogrula(evcilHayvanId, ad, baslangic, bitis) is not null) return null;
        if (!await OkuyabilirMiAsync(evcilHayvanId)) return null;

        var sorgu = veriBaglami.AsiKayitlari.AsNoTracking().Where(asiKaydi => asiKaydi.EvcilHayvanId == evcilHayvanId);
        if (!string.IsNullOrWhiteSpace(ad))
        {
            var metin = ad.Trim().ToLower();
            sorgu = sorgu.Where(asiKaydi => asiKaydi.AsiAdi.ToLower().Contains(metin));
        }
        if (baslangic is { } f) sorgu = sorgu.Where(asiKaydi => asiKaydi.UygulamaTarihi >= f);
        if (bitis is { } t) sorgu = sorgu.Where(asiKaydi => asiKaydi.UygulamaTarihi <= t);
        if (yalnizcaYaklasanlar)
        {
            var bugun = DateOnly.FromDateTime(DateTime.Today);
            sorgu = sorgu.Where(asiKaydi => asiKaydi.SonrakiDozTarihi >= bugun);
        }
        return await sorgu.OrderByDescending(asiKaydi => asiKaydi.UygulamaTarihi).ThenByDescending(asiKaydi => asiKaydi.Id).ToListAsync();
    }

    public async Task<AsiKaydiFormModeli?> FormGetirAsync(int id)
    {
        var asiKaydi = await veriBaglami.AsiKayitlari.AsNoTracking().FirstOrDefaultAsync(asiKaydi => asiKaydi.Id == id);
        if (asiKaydi is null || !await YazabilirMiAsync(asiKaydi.EvcilHayvanId))
        {
            return null;
        }

        return new AsiKaydiFormModeli
        {
            Id = asiKaydi.Id,
            EvcilHayvanId = asiKaydi.EvcilHayvanId,
            AsiAdi = asiKaydi.AsiAdi,
            UygulamaTarihi = asiKaydi.UygulamaTarihi,
            SonrakiDozTarihi = asiKaydi.SonrakiDozTarihi
        };
    }

    public async Task<string?> KaydetAsync(AsiKaydiFormModeli model)
    {
        if (!await YazabilirMiAsync(model.EvcilHayvanId))
        {
            return YazmaYetkisiMesaji;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        AsiKaydi? asiKaydi;
        if (model.Id == 0)
        {
            asiKaydi = new AsiKaydi { EvcilHayvanId = model.EvcilHayvanId };
        }
        else
        {
            asiKaydi = await veriBaglami.AsiKayitlari.FirstOrDefaultAsync(asiKaydi => asiKaydi.Id == model.Id);
            if (asiKaydi is null)
            {
                return BulunamadiMesaji;
            }

            // Kayıt başka hayvana taşınamaz; PetId değiştirilmiş istek reddedilir.
            if (asiKaydi.EvcilHayvanId != model.EvcilHayvanId || !await YazabilirMiAsync(asiKaydi.EvcilHayvanId))
            {
                return YazmaYetkisiMesaji;
            }
        }

        asiKaydi.AsiAdi = model.AsiAdi.Trim();
        asiKaydi.UygulamaTarihi = model.UygulamaTarihi!.Value;
        asiKaydi.SonrakiDozTarihi = model.SonrakiDozTarihi;

        if (model.Id == 0)
        {
            veriBaglami.AsiKayitlari.Add(asiKaydi);
        }

        await veriBaglami.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SilAsync(int id)
    {
        var asiKaydi = await veriBaglami.AsiKayitlari.FirstOrDefaultAsync(asiKaydi => asiKaydi.Id == id);
        if (asiKaydi is null)
        {
            return BulunamadiMesaji;
        }

        if (!await YazabilirMiAsync(asiKaydi.EvcilHayvanId))
        {
            return YazmaYetkisiMesaji;
        }

        veriBaglami.AsiKayitlari.Remove(asiKaydi);
        await veriBaglami.SaveChangesAsync();
        return null;
    }
}
