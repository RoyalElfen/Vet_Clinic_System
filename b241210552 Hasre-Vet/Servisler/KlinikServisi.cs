using System.Globalization;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

public class KlinikServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    private static readonly CultureInfo TurkceKultur = CultureInfo.GetCultureInfo("tr-TR");

    // Herkese açık bilgiler (ana sayfadakiler); e-posta ve telefon gibi kişisel alanlar verilmez.
    public async Task<List<HizmetRehberOgesi>> HizmetListesiniGetirAsync() =>
        await veriBaglami.KlinikHizmetleri.AsNoTracking().OrderBy(klinikHizmeti => klinikHizmeti.Id)
            .Select(klinikHizmeti => new HizmetRehberOgesi(klinikHizmeti.Id, klinikHizmeti.Ad, klinikHizmeti.SureDakika, klinikHizmeti.Ucret))
            .ToListAsync();

    public async Task<List<VeterinerRehberOgesi>> VeterinerListesiniGetirAsync()
    {
        var veterinerler = await veriBaglami.Veterinerler.AsNoTracking()
            .Include(veteriner => veteriner.Kullanici)
            .Include(veteriner => veteriner.Uzmanliklar)
            .Include(veteriner => veteriner.VeterinerHizmetleri).ThenInclude(veterinerHizmeti => veterinerHizmeti.KlinikHizmeti)
            .OrderBy(veteriner => veteriner.Id)
            .ToListAsync();

        return veterinerler.Select(veteriner => new VeterinerRehberOgesi(
            veteriner.Id,
            $"{veteriner.Kullanici!.Ad} {veteriner.Kullanici.Soyad}",
            veteriner.Uzmanliklar.Select(uzmanlik => uzmanlik.Ad).Order().ToList(),
            veteriner.VeterinerHizmetleri.OrderBy(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId)
                .Select(veterinerHizmeti => new SecenekOgesi(veterinerHizmeti.KlinikHizmetiId, veterinerHizmeti.KlinikHizmeti!.Ad)).ToList()))
            .ToList();
    }

    public async Task<AnaSayfaGorunumModeli> AnaSayfaGetirAsync()
    {
        var klinik = await veriBaglami.Klinikler.AsNoTracking()
            .Include(klinik => klinik.CalismaSaatleri)
            .OrderBy(klinik => klinik.Id)
            .FirstOrDefaultAsync();

        var hizmetler = await veriBaglami.KlinikHizmetleri.AsNoTracking()
            .OrderBy(klinikHizmeti => klinikHizmeti.Id)
            .ToListAsync();

        var veterinerler = await veriBaglami.Veterinerler.AsNoTracking()
            .Include(veteriner => veteriner.Kullanici)
            .Include(veteriner => veteriner.Uzmanliklar)
            .OrderBy(veteriner => veteriner.Id)
            .ToListAsync();

        return new AnaSayfaGorunumModeli
        {
            Klinik = klinik is null ? null : new KlinikGorunumModeli(klinik.Ad, klinik.Adres, klinik.Telefon),
            // Hafta Pazartesi gününden başlar.
            CalismaSaatleri = klinik?.CalismaSaatleri
                .OrderBy(klinikCalismaSaati => ((int)klinikCalismaSaati.Gun + 6) % 7)
                .Select(klinikCalismaSaati => new CalismaSaatiGorunumModeli(klinikCalismaSaati.Gun, klinikCalismaSaati.AcilisSaati, klinikCalismaSaati.KapanisSaati, klinikCalismaSaati.KapaliMi))
                .ToList() ?? [],
            Hizmetler = hizmetler
                .Select(klinikHizmeti => new HizmetGorunumModeli(klinikHizmeti.Ad, klinikHizmeti.Aciklama, klinikHizmeti.SureDakika, klinikHizmeti.Ucret, SimgeGetir(klinikHizmeti.Ad)))
                .ToList(),
            Veterinerler = veterinerler
                .Select(veteriner => new VeterinerGorunumModeli(
                    $"{veteriner.Kullanici!.Ad} {veteriner.Kullanici.Soyad}",
                    veteriner.FotografYolu,
                    veteriner.Uzmanliklar.Select(uzmanlik => uzmanlik.Ad).Order().ToList()))
                .ToList()
        };
    }

    public async Task<KlinikAyarlariFormModeli> AyarlariGetirAsync()
    {
        var klinik = await veriBaglami.Klinikler.AsNoTracking().Include(klinik => klinik.CalismaSaatleri).OrderBy(klinik => klinik.Id).FirstOrDefaultAsync();

        return new KlinikAyarlariFormModeli
        {
            Ad = klinik?.Ad ?? string.Empty,
            Adres = klinik?.Adres ?? string.Empty,
            Telefon = klinik?.Telefon ?? string.Empty,
            Gunler = Enum.GetValues<DayOfWeek>()
                .OrderBy(d => ((int)d + 6) % 7)
                .Select(gun =>
                {
                    var saat = klinik?.CalismaSaatleri.FirstOrDefault(klinikCalismaSaati => klinikCalismaSaati.Gun == gun);
                    return new GunSaatiFormModeli
                    {
                        Gun = gun,
                        AcilisSaati = saat?.AcilisSaati,
                        KapanisSaati = saat?.KapanisSaati,
                        KapaliMi = saat?.KapaliMi ?? true
                    };
                })
                .ToList()
        };
    }

    // Tek klinik kuralı: mevcut kayıt güncellenir, yalnızca hiç yoksa oluşturulur.
    public async Task<string?> AyarlariKaydetAsync(KlinikAyarlariFormModeli model)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        if (string.IsNullOrWhiteSpace(model.Ad) || string.IsNullOrWhiteSpace(model.Adres) || string.IsNullOrWhiteSpace(model.Telefon))
        {
            return "Klinik adı, adres ve telefon zorunludur.";
        }

        // Yedi farklı ve geçerli gün değeri gelmelidir (0-6).
        if (model.Gunler.Count != 7 || model.Gunler.Any(gunSaatiFormModeli => !Enum.IsDefined(gunSaatiFormModeli.Gun)) ||
            model.Gunler.Select(gunSaatiFormModeli => gunSaatiFormModeli.Gun).Distinct().Count() != 7)
        {
            return "Haftanın yedi günü için geçerli bilgi gönderilmelidir.";
        }

        if (model.Gunler.Any(gunSaatiFormModeli => !gunSaatiFormModeli.KapaliMi && (gunSaatiFormModeli.AcilisSaati is null || gunSaatiFormModeli.KapanisSaati is null || gunSaatiFormModeli.KapanisSaati <= gunSaatiFormModeli.AcilisSaati)))
        {
            return "Açık günlerde açılış ve kapanış saati girilmeli, kapanış açılıştan sonra olmalıdır.";
        }

        // Yeni saatlerin dışında kalacak veteriner müsaitlikleri varsa değişiklik reddedilir.
        await using var islem = await veriBaglami.Database.BeginTransactionAsync();
        var musaitlikler = await veriBaglami.VeterinerMusaitlikleri
            .Include(veterinerMusaitligi => veterinerMusaitligi.Veteriner!.Kullanici)
            .ToListAsync();
        var cakismalar = musaitlikler
            .Where(veterinerMusaitligi =>
            {
                var gun = model.Gunler.First(gunSaatiFormModeli => gunSaatiFormModeli.Gun == veterinerMusaitligi.Gun);
                return gun.KapaliMi || veterinerMusaitligi.BaslangicZamani < gun.AcilisSaati || veterinerMusaitligi.BitisZamani > gun.KapanisSaati;
            })
            .Select(veterinerMusaitligi => $"{veterinerMusaitligi.Veteriner!.Kullanici!.Ad} {veterinerMusaitligi.Veteriner.Kullanici.Soyad} ({TurkceKultur.DateTimeFormat.GetDayName(veterinerMusaitligi.Gun)} {veterinerMusaitligi.BaslangicZamani:HH\\:mm}-{veterinerMusaitligi.BitisZamani:HH\\:mm})")
            .ToList();
        if (cakismalar.Count > 0)
        {
            return "Bazı veteriner müsaitlikleri yeni saatlerin dışında kalıyor. Önce bunları düzenleyin: " + string.Join(", ", cakismalar);
        }

        // Müsaitlik kaydı olmasa da mevcut gelecek randevular korunur.
        var simdi = DateTime.Now;
        var yaklasanlar = await veriBaglami.Randevular.AsNoTracking()
            .Where(randevu => randevu.BitisZamani > simdi &&
                (randevu.Durum == RandevuDurumu.Beklemede || randevu.Durum == RandevuDurumu.Onaylandi))
            .ToListAsync();
        if (yaklasanlar.Any(randevu =>
        {
            var gun = model.Gunler.First(gunSaatiFormModeli => gunSaatiFormModeli.Gun == randevu.BaslangicZamani.DayOfWeek);
            return gun.KapaliMi || randevu.BaslangicZamani.Date != randevu.BitisZamani.Date ||
                TimeOnly.FromDateTime(randevu.BaslangicZamani) < gun.AcilisSaati ||
                TimeOnly.FromDateTime(randevu.BitisZamani) > gun.KapanisSaati;
        }))
        {
            return "Yeni çalışma saatlerinin dışında kalan gelecek randevular var. Önce randevuları düzenleyin.";
        }

        var klinik = await veriBaglami.Klinikler.Include(klinik => klinik.CalismaSaatleri).OrderBy(klinik => klinik.Id).FirstOrDefaultAsync();
        if (klinik is null)
        {
            klinik = new Klinik();
            veriBaglami.Klinikler.Add(klinik);
        }

        klinik.Ad = model.Ad.Trim();
        klinik.Adres = model.Adres.Trim();
        klinik.Telefon = model.Telefon.Trim();

        foreach (var gun in model.Gunler)
        {
            var saat = klinik.CalismaSaatleri.FirstOrDefault(klinikCalismaSaati => klinikCalismaSaati.Gun == gun.Gun);
            if (saat is null)
            {
                saat = new KlinikCalismaSaati { Gun = gun.Gun };
                klinik.CalismaSaatleri.Add(saat);
            }

            saat.KapaliMi = gun.KapaliMi;
            saat.AcilisSaati = gun.KapaliMi ? null : gun.AcilisSaati;
            saat.KapanisSaati = gun.KapaliMi ? null : gun.KapanisSaati;
        }

        await veriBaglami.SaveChangesAsync();
        await islem.CommitAsync();
        return null;
    }

    private static string SimgeGetir(string hizmetAdi) => hizmetAdi switch
    {
        "Genel Muayene" => "bi-clipboard2-pulse",
        "Aşılama" => "bi-shield-plus",
        "Cerrahi" => "bi-bandaid",
        "Diş Sağlığı" => "bi-stars",
        "Tıraş ve Bakım" => "bi-scissors",
        "Laboratuvar Testleri" => "bi-eyedropper",
        _ => "bi-heart-pulse"
    };
}
