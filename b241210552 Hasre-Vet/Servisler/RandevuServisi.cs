using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

// Okuma: Admin hepsini, veteriner kendi randevularını, üye kendi hayvanlarının randevularını görür.
// Yazma: üye kendi hayvanı için oluşturur/düzenler/iptal eder; onay-red-tamamlama yalnız Admin veya ilgili veterinerdedir.
// Süre, ücret ve bitiş zamanı her zaman sunucuda hesaplanır.
public class RandevuServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public const string BulunamadiMesaji = "Randevu bulunamadı.";
    public const string YetkiMesaji = "Bu randevu için işlem yetkiniz yok.";
    public const string HayvanYetkiMesaji = "Yalnızca kendi evcil hayvanınız için randevu alabilirsiniz.";
    public const string GecmisZamanMesaji = "Geçmiş bir zamana randevu alınamaz.";
    public const string DoluMesaji = "Seçilen saatte veteriner veya hayvan için başka bir randevu var.";

    // Süreç içi istekleri sıraya alır; süreçler arası koruma SQLite transaction ile sağlanır.
    private static readonly SemaphoreSlim YazmaKilidi = new(1, 1);
    private const int SaatAdimiDakika = 15;

    // ---------- Okuma ----------

    // YETKİLENDİRME + LINQ: Her kullanıcı yalnızca yetkisi olan randevuları görür.
    // Yönetici hepsini, veteriner kendi hastalarının randevularını, üye ise yalnızca kendi evcil hayvanlarının randevularını görür.
    // Where koşulları SQL'e çevrilir; yetkisiz kayıtlar veritabanından hiç çekilmez.
    private IQueryable<Randevu> GorunurRandevular()
    {
        var sorgu = veriBaglami.Randevular
            .Include(randevu => randevu.EvcilHayvan).ThenInclude(evcilHayvan => evcilHayvan!.Sahip)
            .Include(randevu => randevu.Veteriner).ThenInclude(veteriner => veteriner!.Kullanici)
            .Include(randevu => randevu.KlinikHizmeti)
            .Include(randevu => randevu.MuayeneNotlari)
            .AsQueryable();
        if (yetki.KullaniciId is not { } kullaniciId) return sorgu.Where(randevu => false);
        if (yetki.YoneticiMi) return sorgu;
        if (yetki.VeterinerMi) return sorgu.Where(randevu => randevu.Veteriner!.KullaniciId == kullaniciId);
        if (yetki.UyeMi) return sorgu.Where(randevu => randevu.EvcilHayvan!.SahipId == kullaniciId);
        return sorgu.Where(randevu => false);
    }

    public Task<List<Randevu>> ListeGetirAsync() =>
        GorunurRandevular().AsNoTracking().OrderByDescending(randevu => randevu.BaslangicZamani).ToListAsync();

    public Task<Randevu?> GetirAsync(int id) => GorunurRandevular().AsNoTracking().FirstOrDefaultAsync(randevu => randevu.Id == id);

    // Veteriner takvimi: yalnızca kendi randevuları, başlangıç zamanına göre (eskiden yeniye).
    public async Task<List<Randevu>> TakvimGetirAsync(DateTime baslangic, DateTime bitis)
    {
        if (!yetki.VeterinerMi || yetki.KullaniciId is not { } kullaniciId || bitis <= baslangic) return [];
        return await GorunurRandevular().AsNoTracking()
            .Where(randevu => randevu.Veteriner!.KullaniciId == kullaniciId && randevu.BaslangicZamani >= baslangic && randevu.BaslangicZamani < bitis)
            .OrderBy(randevu => randevu.BaslangicZamani).ToListAsync();
    }

    // Hayvanın tamamlanmış randevuları; Visible() sahiplik/veteriner kapsamını uygular.
    public Task<List<Randevu>> HayvanGecmisiniGetirAsync(int evcilHayvanId) =>
        GorunurRandevular().AsNoTracking()
            .Where(randevu => randevu.EvcilHayvanId == evcilHayvanId && randevu.Durum == RandevuDurumu.Tamamlandi)
            .OrderByDescending(randevu => randevu.BaslangicZamani).ToListAsync();

    // ---------- Muayene notu ----------

    // Yalnızca ilgili veteriner, tamamlanmış randevu için not yazar; randevu başına tek not tutulur.
    public async Task<MuayeneNotuFormModeli?> NotFormunuGetirAsync(int randevuId)
    {
        var randevu = await GetirAsync(randevuId);
        if (randevu is null || !KendiVeterineriMi(randevu) || randevu.Durum != RandevuDurumu.Tamamlandi) return null;
        return new MuayeneNotuFormModeli
        {
            RandevuId = randevu.Id,
            NotMetni = randevu.MuayeneNotlari.OrderBy(muayeneNotu => muayeneNotu.Id).FirstOrDefault()?.NotMetni ?? string.Empty
        };
    }

    public async Task<string?> NotKaydetAsync(MuayeneNotuFormModeli model)
    {
        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi) return dogrulamaHatasi;
        await YazmaKilidi.WaitAsync();
        try
        {
            await using var islem = await veriBaglami.Database.BeginTransactionAsync();
            var randevu = await GorunurRandevular().AsNoTracking().FirstOrDefaultAsync(randevu => randevu.Id == model.RandevuId);
            if (randevu is null) return BulunamadiMesaji;
            if (!KendiVeterineriMi(randevu)) return "Muayene notunu yalnızca randevunun veterineri yazabilir.";
            if (randevu.Durum != RandevuDurumu.Tamamlandi) return "Muayene notu yalnızca tamamlanmış randevulara eklenir.";

            var notMetni = await veriBaglami.MuayeneNotlari.OrderBy(muayeneNotu => muayeneNotu.Id)
                .FirstOrDefaultAsync(muayeneNotu => muayeneNotu.RandevuId == randevu.Id);
            if (notMetni is null)
            {
                veriBaglami.MuayeneNotlari.Add(new MuayeneNotu { RandevuId = randevu.Id, NotMetni = model.NotMetni.Trim() });
            }
            else
            {
                notMetni.NotMetni = model.NotMetni.Trim();
            }

            await veriBaglami.SaveChangesAsync();
            await islem.CommitAsync();
            return null;
        }
        finally
        {
            YazmaKilidi.Release();
        }
    }

    // Üye yalnız kendi hayvanı için, Admin her hayvan için randevu oluşturabilir.
    private async Task<bool> HayvanIcinRandevuAlabilirMiAsync(int evcilHayvanId)
    {
        if (yetki.KullaniciId is not { } kullaniciId) return false;
        if (yetki.YoneticiMi) return await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId);
        return yetki.UyeMi && await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.Id == evcilHayvanId && evcilHayvan.SahipId == kullaniciId);
    }

    private bool KendiVeterineriMi(Randevu randevu) =>
        yetki.VeterinerMi && yetki.KullaniciId is { } id && randevu.Veteriner?.KullaniciId == id;

    // Düzenleme ve iptal yetkisi: Admin veya hayvanın sahibi olan üye.
    private bool SahipVeyaYoneticiMi(Randevu randevu) =>
        yetki.YoneticiMi || (yetki.UyeMi && yetki.KullaniciId is { } id && randevu.EvcilHayvan?.Sahip?.Id == id);

    public async Task<RandevuFormModeli?> FormGetirAsync(int id)
    {
        var randevu = await GetirAsync(id);
        if (randevu is null || !SahipVeyaYoneticiMi(randevu) || randevu.Durum != RandevuDurumu.Beklemede || randevu.BaslangicZamani <= DateTime.Now) return null;
        return new RandevuFormModeli
        {
            Id = randevu.Id,
            EvcilHayvanId = randevu.EvcilHayvanId,
            KlinikHizmetiId = randevu.KlinikHizmetiId,
            VeterinerId = randevu.VeterinerId,
            Tarih = DateOnly.FromDateTime(randevu.BaslangicZamani),
            Saat = TimeOnly.FromDateTime(randevu.BaslangicZamani)
        };
    }

    public async Task<RandevuFormSecenekleri> SecenekleriGetirAsync(RandevuFormModeli model)
    {
        var secenekler = new RandevuFormSecenekleri();
        if (yetki.KullaniciId is not { } kullaniciId) return secenekler;

        var evcilHayvanlar = veriBaglami.EvcilHayvanlar.AsNoTracking();
        if (!yetki.YoneticiMi)
        {
            evcilHayvanlar = yetki.UyeMi ? evcilHayvanlar.Where(evcilHayvan => evcilHayvan.SahipId == kullaniciId) : evcilHayvanlar.Where(evcilHayvan => false);
        }

        secenekler.EvcilHayvanlar = (await evcilHayvanlar.OrderBy(evcilHayvan => evcilHayvan.Ad).ToListAsync()).Select(evcilHayvan => new SecenekOgesi(evcilHayvan.Id, evcilHayvan.Ad)).ToList();
        secenekler.Hizmetler = (await veriBaglami.KlinikHizmetleri.AsNoTracking().OrderBy(klinikHizmeti => klinikHizmeti.Ad).ToListAsync())
            .Select(klinikHizmeti => new SecenekOgesi(klinikHizmeti.Id, $"{klinikHizmeti.Ad} ({klinikHizmeti.SureDakika} dk, {klinikHizmeti.Ucret:0.##} ₺)")).ToList();
        secenekler.Veterinerler = await VeterinerleriGetirAsync(model.KlinikHizmetiId);
        if (model.Tarih is { } tarih)
        {
            secenekler.Saatler = await MusaitSaatleriGetirAsync(model.KlinikHizmetiId, model.VeterinerId, model.EvcilHayvanId, tarih, model.Id);
        }

        return secenekler;
    }

    public async Task<List<SecenekOgesi>> VeterinerleriGetirAsync(int hizmetId)
    {
        if (yetki.KullaniciId is null || (!yetki.YoneticiMi && !yetki.UyeMi) || hizmetId <= 0) return [];
        var veterinerler = await veriBaglami.Veterinerler.AsNoTracking()
            .Where(veteriner => veteriner.VeterinerHizmetleri.Any(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId == hizmetId))
            .OrderBy(veteriner => veteriner.Kullanici!.Ad).ThenBy(veteriner => veteriner.Kullanici!.Soyad)
            .Select(veteriner => new { veteriner.Id, veteriner.Kullanici!.Ad, veteriner.Kullanici.Soyad }).ToListAsync();
        return veterinerler.Select(v => new SecenekOgesi(v.Id, $"{v.Ad} {v.Soyad}")).ToList();
    }

    public async Task<(int Status, string? Message)> VeterinerIsteginiKontrolEtAsync(int hizmetId)
    {
        if (yetki.KullaniciId is null) return (401, "Oturum açmanız gerekir.");
        if (!yetki.YoneticiMi && !yetki.UyeMi) return (403, "Bu işlem için yönetici veya üye yetkisi gerekir.");
        if (hizmetId <= 0) return (400, "Geçerli bir hizmet seçiniz.");
        return await HizmetVarMiAsync(hizmetId) ? (200, null) : (404, "Hizmet bulunamadı.");
    }

    public static string? SaatTarihiniDogrula(DateOnly? tarih)
    {
        if (tarih is null || tarih == default(DateOnly)) return "Tarih zorunludur.";
        if (tarih < DateOnly.FromDateTime(DateTime.Today)) return "Geçmiş bir tarih seçilemez.";
        if (tarih == DateOnly.MaxValue) return "Seçilen tarih desteklenen aralığın dışındadır.";
        return null;
    }

    // API için istek denetimi: (HTTP durum kodu, mesaj). Başkasının hayvanı/randevusu "bulunamadı" sayılır, bilgi sızdırılmaz.
    public async Task<(int Status, string? Message)> SaatIsteginiKontrolEtAsync(int hizmetId, int veterinerId, int evcilHayvanId, int haricTutulanId)
    {
        if (yetki.KullaniciId is null) return (401, "Oturum açmanız gerekir.");
        if (!yetki.YoneticiMi && !yetki.UyeMi) return (403, "Randevu saatlerini yalnızca yönetici veya üye görebilir.");
        if (hizmetId <= 0 || veterinerId <= 0 || evcilHayvanId <= 0 || haricTutulanId < 0) return (400, "Hizmet, veteriner ve hayvan seçimi geçersiz.");
        if (!await HayvanIcinRandevuAlabilirMiAsync(evcilHayvanId)) return (404, "Evcil hayvan bulunamadı.");
        if (!await veriBaglami.KlinikHizmetleri.AnyAsync(klinikHizmeti => klinikHizmeti.Id == hizmetId)) return (404, "Hizmet bulunamadı.");
        if (!await veriBaglami.Veterinerler.AnyAsync(veteriner => veteriner.Id == veterinerId)) return (404, "Veteriner bulunamadı.");
        if (!await HizmetiVeriyorMuAsync(veterinerId, hizmetId)) return (400, "Seçilen veteriner bu hizmeti vermiyor.");
        if (haricTutulanId > 0)
        {
            var mevcut = await GetirAsync(haricTutulanId);
            if (mevcut is null || !SahipVeyaYoneticiMi(mevcut)) return (404, BulunamadiMesaji);
            if (mevcut.Durum != RandevuDurumu.Beklemede || mevcut.BaslangicZamani <= DateTime.Now)
                return (400, "Yalnızca gelecekteki beklemedeki randevular düzenlenebilir.");
        }
        return (200, null);
    }

    // Hizmetin var olup olmadığı API'de 404 için kullanılır.
    public Task<bool> HizmetVarMiAsync(int hizmetId) => veriBaglami.KlinikHizmetleri.AnyAsync(klinikHizmeti => klinikHizmeti.Id == hizmetId);

    // Seçilebilir başlangıç saatleri: kurallarla aynı kontrol her aday saat için çalıştırılır.
    public async Task<List<string>> MusaitSaatleriGetirAsync(int hizmetId, int veterinerId, int evcilHayvanId, DateOnly tarih, int haricTutulanId = 0)
    {
        if (SaatTarihiniDogrula(tarih) is not null) return [];
        if (!await HayvanIcinRandevuAlabilirMiAsync(evcilHayvanId) || haricTutulanId < 0) return [];
        var hizmet = await veriBaglami.KlinikHizmetleri.AsNoTracking().FirstOrDefaultAsync(klinikHizmeti => klinikHizmeti.Id == hizmetId);
        if (hizmet is null || !await HizmetiVeriyorMuAsync(veterinerId, hizmetId)) return [];

        var mevcut = haricTutulanId == 0 ? null : await GetirAsync(haricTutulanId);
        if (haricTutulanId != 0 && (mevcut is null || !SahipVeyaYoneticiMi(mevcut) ||
            mevcut.Durum != RandevuDurumu.Beklemede || mevcut.BaslangicZamani <= DateTime.Now)) return [];
        var sure = mevcut is not null && mevcut.KlinikHizmetiId == hizmetId
            ? mevcut.SureDakika : hizmet.SureDakika;
        if (sure is < 5 or > 480 || tarih == DateOnly.MaxValue) return [];

        var gun = await GunuYukleAsync(veterinerId, evcilHayvanId, tarih, haricTutulanId);
        var saatler = new SortedSet<TimeOnly>();
        foreach (var blok in gun.Musaitlik)
        {
            // Dakika sayacı gece yarısında sarmaz.
            for (var dakika = blok.BaslangicZamani.Hour * 60 + blok.BaslangicZamani.Minute;
                dakika + sure <= blok.BitisZamani.Hour * 60 + blok.BitisZamani.Minute;
                dakika += SaatAdimiDakika)
            {
                var t = new TimeOnly(dakika / 60, dakika % 60);
                var baslangic = tarih.ToDateTime(t);
                if (ZamaniKontrolEt(gun, baslangic, baslangic.AddMinutes(sure)) is null) saatler.Add(t);
            }
        }

        return saatler.Select(t => t.ToString("HH:mm")).ToList();
    }

    // ---------- Zaman kuralları ----------

    private record GunKurallari(DayOfWeek Gun, KlinikCalismaSaati? KlinikSaati, List<VeterinerMusaitligi> Musaitlik,
        List<Randevu> DoluRandevular);

    // RANDEVU ÇAKIŞMASI (1/2): Seçilen günün kuralları tek seferde yüklenir:
    // klinik çalışma saati, veterinerin müsaitliği ve o gün veteriner veya hayvana ait diğer randevular.
    // Reddedilen ve iptal edilen randevular saati meşgul etmediği için sorguya alınmaz.
    private async Task<GunKurallari> GunuYukleAsync(int veterinerId, int evcilHayvanId, DateOnly tarih, int haricTutulanId)
    {
        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);
        var saatler = await veriBaglami.KlinikCalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(klinikCalismaSaati => klinikCalismaSaati.Gun == tarih.DayOfWeek);
        var musaitlik = await veriBaglami.VeterinerMusaitlikleri.AsNoTracking()
            .Where(veterinerMusaitligi => veterinerMusaitligi.VeterinerId == veterinerId && veterinerMusaitligi.Gun == tarih.DayOfWeek).ToListAsync();
        var dolu = await veriBaglami.Randevular.AsNoTracking()
            .Where(randevu => randevu.Id != haricTutulanId && randevu.BaslangicZamani < gunSonu && randevu.BitisZamani > gunBasi
                && randevu.Durum != RandevuDurumu.Reddedildi && randevu.Durum != RandevuDurumu.IptalEdildi
                && (randevu.VeterinerId == veterinerId || randevu.EvcilHayvanId == evcilHayvanId))
            .ToListAsync();
        return new GunKurallari(tarih.DayOfWeek, saatler, musaitlik, dolu);
    }

    // Hata mesajı döner; uygunsa null.
    // RANDEVU ÇAKIŞMASI (2/2): Zaman uygun mu diye sırayla kontrol edilir (geçmiş, klinik saati, veteriner müsaitliği, çakışma).
    // İki randevu yalnızca "yeni.başlangıç < eski.bitiş ve yeni.bitiş > eski.başlangıç" ise çakışır;
    // bu yüzden biri biter bitmez diğeri başlayabilir (bitişik randevuya izin verilir).
    private static string? ZamaniKontrolEt(GunKurallari gun, DateTime baslangic, DateTime bitis)
    {
        if (baslangic <= DateTime.Now) return GecmisZamanMesaji;
        if (bitis <= baslangic) return "Randevu süresi geçersiz.";
        if (baslangic.Date != bitis.Date) return "Randevu aynı gün içinde bitmelidir.";

        var baslangicZamani = TimeOnly.FromDateTime(baslangic);
        var bitisZamani = TimeOnly.FromDateTime(bitis);
        if (gun.KlinikSaati is not { KapaliMi: false, AcilisSaati: { } acik, KapanisSaati: { } kapanis })
            return "Klinik seçilen günde kapalıdır.";
        if (baslangicZamani < acik || bitisZamani > kapanis)
            return "Randevu klinik çalışma saatleri içinde tamamlanmalıdır.";
        if (!gun.Musaitlik.Any(veterinerMusaitligi => veterinerMusaitligi.BaslangicZamani <= baslangicZamani && veterinerMusaitligi.BitisZamani >= bitisZamani))
            return "Randevunun tamamı veterinerin müsait olduğu saat aralığına sığmalıdır.";
        if (gun.DoluRandevular.Any(randevu => randevu.BaslangicZamani < bitis && randevu.BitisZamani > baslangic)) return DoluMesaji;
        return null;
    }

    private Task<bool> HizmetiVeriyorMuAsync(int veterinerId, int hizmetId) =>
        veriBaglami.VeterinerHizmetleri.AnyAsync(veterinerHizmeti => veterinerHizmeti.VeterinerId == veterinerId && veterinerHizmeti.KlinikHizmetiId == hizmetId);

    // ---------- Oluşturma ve güncelleme ----------

    // Randevu kaydı: önce model doğrulanır, sonra kilit + transaction altında kontrol ve yazma yapılır.
    // Böylece aynı anda gelen iki istek aynı saate randevu alamaz.
    public async Task<string?> KaydetAsync(RandevuFormModeli model)
    {
        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi) return dogrulamaHatasi;
        await YazmaKilidi.WaitAsync();
        try
        {
            // SQLite immediate transaction: kontrol ve yazma aynı DB kilidi altındadır.
            await using var islem = await veriBaglami.Database.BeginTransactionAsync();
            if (!await HayvanIcinRandevuAlabilirMiAsync(model.EvcilHayvanId)) return HayvanYetkiMesaji;
            var hizmet = await veriBaglami.KlinikHizmetleri.AsNoTracking().FirstOrDefaultAsync(klinikHizmeti => klinikHizmeti.Id == model.KlinikHizmetiId);
            if (hizmet is null) return "Hizmet bulunamadı.";
            if (!await veriBaglami.Veterinerler.AnyAsync(veteriner => veteriner.Id == model.VeterinerId)) return "Veteriner bulunamadı.";
            if (!await HizmetiVeriyorMuAsync(model.VeterinerId, hizmet.Id)) return "Seçilen veteriner bu hizmeti vermiyor.";

            Randevu randevu;
            if (model.Id == 0)
            {
                randevu = new Randevu { Durum = RandevuDurumu.Beklemede };
            }
            else
            {
                var bulunan = await GorunurRandevular().AsNoTracking().FirstOrDefaultAsync(randevu => randevu.Id == model.Id);
                if (bulunan is null) return BulunamadiMesaji;
                if (!SahipVeyaYoneticiMi(bulunan)) return YetkiMesaji;
                if (bulunan.Durum != RandevuDurumu.Beklemede) return "Yalnızca beklemedeki randevular düzenlenebilir.";
                if (bulunan.BaslangicZamani <= DateTime.Now) return "Geçmiş randevular düzenlenemez.";
                if (!await HayvanIcinRandevuAlabilirMiAsync(bulunan.EvcilHayvanId)) return HayvanYetkiMesaji;
                randevu = bulunan;
            }

            // Hizmet aynı kaldıysa randevu anındaki süre ve ücret korunur.
            var ayniHizmet = model.Id != 0 && randevu.KlinikHizmetiId == hizmet.Id;
            var sure = ayniHizmet ? randevu.SureDakika : hizmet.SureDakika;
            var ucret = ayniHizmet ? randevu.Ucret : hizmet.Ucret;
            if (sure is < 5 or > 480 || ucret is < 0 or > 1000000)
                return "Hizmet süresi veya ücreti geçersiz.";
            var baslangic = model.Tarih!.Value.ToDateTime(model.Saat!.Value);
            if (model.Tarih == DateOnly.MaxValue) return "Geçerli bir randevu tarihi seçiniz.";
            var bitis = baslangic.AddMinutes(sure);

            var gun = await GunuYukleAsync(model.VeterinerId, model.EvcilHayvanId, model.Tarih.Value, model.Id);
            if (ZamaniKontrolEt(gun, baslangic, bitis) is { } saatHatasi) return saatHatasi;

            randevu.EvcilHayvanId = model.EvcilHayvanId;
            randevu.VeterinerId = model.VeterinerId;
            randevu.KlinikHizmetiId = hizmet.Id;
            randevu.BaslangicZamani = baslangic;
            randevu.BitisZamani = bitis;
            randevu.SureDakika = sure;
            randevu.Ucret = ucret;
            randevu.Durum = RandevuDurumu.Beklemede;

            if (model.Id == 0) veriBaglami.Randevular.Add(randevu);
            else DegisiklikleriTakipEt(randevu);
            await veriBaglami.SaveChangesAsync();
            await islem.CommitAsync();
            model.Id = randevu.Id;
            return null;
        }
        finally
        {
            YazmaKilidi.Release();
        }
    }

    // ---------- Durum geçişleri ----------

    public Task<string?> OnaylaAsync(int id) => DurumuDegistirAsync(id, RandevuDurumu.Onaylandi);
    public Task<string?> ReddetAsync(int id) => DurumuDegistirAsync(id, RandevuDurumu.Reddedildi);
    public Task<string?> TamamlaAsync(int id) => DurumuDegistirAsync(id, RandevuDurumu.Tamamlandi);
    public Task<string?> IptalEtAsync(int id) => DurumuDegistirAsync(id, RandevuDurumu.IptalEdildi);

    // Durum geçişleri (Beklemede → Onaylandı → Tamamlandı, iptal/red) tek yerden yapılır;
    // kimin hangi geçişi yapabileceği ve zamanın uygunluğu burada kontrol edilir.
    private async Task<string?> DurumuDegistirAsync(int id, RandevuDurumu hedefDurum)
    {
        await YazmaKilidi.WaitAsync();
        try
        {
            await using var islem = await veriBaglami.Database.BeginTransactionAsync();
            var randevu = await GorunurRandevular().AsNoTracking().FirstOrDefaultAsync(randevu => randevu.Id == id);
            if (randevu is null) return BulunamadiMesaji;

            var veterinereGore = yetki.YoneticiMi || KendiVeterineriMi(randevu);
            var simdi = DateTime.Now;
            switch (hedefDurum)
            {
                case RandevuDurumu.Onaylandi or RandevuDurumu.Reddedildi:
                    if (!veterinereGore) return "Randevuyu yalnızca yönetici veya ilgili veteriner onaylayabilir ya da reddedebilir.";
                    if (randevu.Durum != RandevuDurumu.Beklemede) return "Yalnızca beklemedeki randevular onaylanabilir veya reddedilebilir.";
                    if (hedefDurum == RandevuDurumu.Onaylandi && randevu.BaslangicZamani <= simdi) return "Zamanı geçmiş randevu onaylanamaz.";
                    if (hedefDurum == RandevuDurumu.Onaylandi)
                    {
                        if (!await HizmetiVeriyorMuAsync(randevu.VeterinerId, randevu.KlinikHizmetiId))
                            return "Seçilen veteriner bu hizmeti vermiyor.";
                        var gun = await GunuYukleAsync(randevu.VeterinerId, randevu.EvcilHayvanId, DateOnly.FromDateTime(randevu.BaslangicZamani), randevu.Id);
                        if (ZamaniKontrolEt(gun, randevu.BaslangicZamani, randevu.BitisZamani) is { } hata) return hata;
                    }
                    break;
                case RandevuDurumu.Tamamlandi:
                    if (!veterinereGore) return "Randevuyu yalnızca yönetici veya ilgili veteriner tamamlayabilir.";
                    if (randevu.Durum != RandevuDurumu.Onaylandi) return "Yalnızca onaylanmış randevular tamamlanabilir.";
                    if (randevu.BitisZamani > simdi) return "Randevu bitmeden tamamlanamaz.";
                    break;
                case RandevuDurumu.IptalEdildi:
                    if (!SahipVeyaYoneticiMi(randevu)) return YetkiMesaji;
                    if (randevu.Durum is not (RandevuDurumu.Beklemede or RandevuDurumu.Onaylandi)) return "Bu randevu iptal edilemez.";
                    if (randevu.BaslangicZamani <= simdi) return "Zamanı geçmiş randevu iptal edilemez.";
                    break;
                default:
                    return "Geçersiz durum.";
            }

            randevu.Durum = hedefDurum;
            DegisiklikleriTakipEt(randevu);
            await veriBaglami.SaveChangesAsync();
            await islem.CommitAsync();
            return null;
        }
        finally
        {
            YazmaKilidi.Release();
        }
    }

    // Güncel DB verisiyle karar alındıktan sonra izlenen nesne güncellenir.
    private void DegisiklikleriTakipEt(Randevu randevu)
    {
        var takipEdilen = veriBaglami.Randevular.Local.FirstOrDefault(kayit => kayit.Id == randevu.Id);
        if (takipEdilen is null) veriBaglami.Entry(randevu).State = EntityState.Modified;
        else veriBaglami.Entry(takipEdilen).CurrentValues.SetValues(randevu);
    }

    // ---------- Silme ----------

    // Geçmiş korunur: yalnızca Admin, gelecekteki beklemede/reddedilmiş/iptal kayıtları silebilir.
    public async Task<string?> SilAsync(int id)
    {
        if (!yetki.YoneticiMi) return YetkiBilgisi.YetkiMesaji;
        await YazmaKilidi.WaitAsync();
        try
        {
            await using var islem = await veriBaglami.Database.BeginTransactionAsync();
            var randevu = await veriBaglami.Randevular.AsNoTracking().FirstOrDefaultAsync(randevu => randevu.Id == id);
            if (randevu is null) return BulunamadiMesaji;
            if (randevu.Durum is RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi || randevu.BaslangicZamani <= DateTime.Now)
                return "Onaylanmış, tamamlanmış veya geçmiş randevular silinemez; geçmiş korunur.";
            if (await veriBaglami.MuayeneNotlari.AnyAsync(muayeneNotu => muayeneNotu.RandevuId == id))
                return "Muayene notu bulunan randevular silinemez.";
            veriBaglami.Randevular.Remove(veriBaglami.Randevular.Local.FirstOrDefault(randevu => randevu.Id == id) ?? randevu);
            await veriBaglami.SaveChangesAsync();
            await islem.CommitAsync();
            return null;
        }
        finally
        {
            YazmaKilidi.Release();
        }
    }
}
