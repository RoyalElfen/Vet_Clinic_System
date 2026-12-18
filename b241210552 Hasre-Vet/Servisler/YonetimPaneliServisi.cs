using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

public class YonetimPaneliServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public const string GecersizAralikMesaji = "Başlangıç tarihi bitiş tarihinden sonra olamaz.";

    // Hizmet bazında randevu sayısı ve tamamlanan randevu cirosu. Yalnız Admin; yetkisizse null döner.
    // Tarih aralığı isteğe bağlıdır (bitiş günü dahil). Geçersiz aralık için hata mesajı döner.
    public async Task<(List<HizmetIstatistigi>? Items, string? Error)> HizmetIstatistikleriniGetirAsync(DateOnly? baslangic = null, DateOnly? bitis = null)
    {
        if (yetki.Kontrol() is { } reddedilen) return (null, reddedilen);
        if (baslangic is not null && bitis is not null && baslangic > bitis) return (null, GecersizAralikMesaji);

        var sorgu = veriBaglami.Randevular.AsNoTracking().AsQueryable();
        if (baslangic is { } f) sorgu = sorgu.Where(randevu => randevu.BaslangicZamani >= f.ToDateTime(TimeOnly.MinValue));
        if (bitis is { } t && t < DateOnly.MaxValue) sorgu = sorgu.Where(randevu => randevu.BaslangicZamani < t.AddDays(1).ToDateTime(TimeOnly.MinValue));

        // SQLite decimal toplayamadığı için ücretler bellekte toplanır.
        var satirlar = await sorgu.Select(randevu => new { randevu.KlinikHizmetiId, randevu.Durum, randevu.Ucret }).ToListAsync();
        var hizmetler = await veriBaglami.KlinikHizmetleri.AsNoTracking().OrderBy(klinikHizmeti => klinikHizmeti.Ad).ToListAsync();
        var ogeler = hizmetler.Select(klinikHizmeti =>
        {
            var kendi = satirlar.Where(r => r.KlinikHizmetiId == klinikHizmeti.Id).ToList();
            var tamamlanan = kendi.Where(r => r.Durum == RandevuDurumu.Tamamlandi).ToList();
            return new HizmetIstatistigi(klinikHizmeti.Id, klinikHizmeti.Ad, kendi.Count, tamamlanan.Count, tamamlanan.Sum(r => r.Ucret));
        }).ToList();
        return (ogeler, null);
    }

    public async Task<YonetimPaneliGorunumModeli?> GetirAsync()
    {
        if (yetki.Kontrol() is not null) return null;
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);
        var ayBaslangici = new DateTime(bugun.Year, bugun.Month, 1);
        var sonrakiAy = ayBaslangici.AddMonths(1);

        // SQLite decimal toplayamadığı için ücretler çekilip bellekte toplanır.
        var tamamlananUcretler = await veriBaglami.Randevular
            .Where(randevu => randevu.Durum == RandevuDurumu.Tamamlandi && randevu.BaslangicZamani >= ayBaslangici && randevu.BaslangicZamani < sonrakiAy)
            .Select(randevu => randevu.Ucret)
            .ToListAsync();

        return new YonetimPaneliGorunumModeli
        {
            UyeSayisi = await (from userRole in veriBaglami.UserRoles
                                 join role in veriBaglami.Roles on userRole.RoleId equals role.Id
                                 where role.Name == Roller.Uye
                                 select userRole.UserId).CountAsync(),
            EvcilHayvanSayisi = await veriBaglami.EvcilHayvanlar.CountAsync(),
            VeterinerSayisi = await veriBaglami.Veterinerler.CountAsync(),
            HizmetSayisi = await veriBaglami.KlinikHizmetleri.CountAsync(),
            BugunRandevuSayisi = await veriBaglami.Randevular.CountAsync(randevu => randevu.BaslangicZamani >= bugun && randevu.BaslangicZamani < yarin),
            BekleyenSayisi = await veriBaglami.Randevular.CountAsync(randevu => randevu.Durum == RandevuDurumu.Beklemede),
            AylikGelir = tamamlananUcretler.Sum(),
            SonRandevular = await veriBaglami.Randevular
                .OrderByDescending(randevu => randevu.BaslangicZamani)
                .Take(8)
                .Select(randevu => new SonRandevuGorunumModeli(
                    randevu.BaslangicZamani,
                    randevu.EvcilHayvan!.Ad,
                    randevu.EvcilHayvan.Sahip!.Ad + " " + randevu.EvcilHayvan.Sahip.Soyad,
                    randevu.Veteriner!.Kullanici!.Ad + " " + randevu.Veteriner.Kullanici.Soyad,
                    randevu.KlinikHizmeti!.Ad,
                    randevu.Ucret,
                    randevu.Durum))
                .ToListAsync()
        };
    }
}
