using System.Security.Claims;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HasreVet.Tests;

// Her test geçici bir SQLite veritabanı kullanır; gerçek veritabanına dokunulmaz.
public sealed class RandevuKuraliTestleri : IDisposable
{
    private readonly string veritabaniDosyasi = Path.Combine(AppContext.BaseDirectory, $"hasrevet-test-{Guid.NewGuid():N}.db");
    private readonly List<ApplicationDbContext> veriBaglamlari = [];
    private readonly ApplicationDbContext veriBaglami;
    private readonly DateOnly day; // Gelecekte bir Çarşamba
    private int hizmetId, genisVeterinerId, darVeterinerId, digerHizmetId, uyeHayvanId, digerHayvanId, ikinciHayvanId;

    public RandevuKuraliTestleri()
    {
        veriBaglami = YeniBaglam();
        veriBaglami.Database.Migrate();
        day = DateOnly.FromDateTime(DateTime.Today).AddDays(14);
        while (day.DayOfWeek != DayOfWeek.Wednesday) day = day.AddDays(1);
        VeriEkle();
    }

    public void Dispose()
    {
        foreach (var c in veriBaglamlari) c.Dispose();
        File.Delete(veritabaniDosyasi);
    }

    private ApplicationDbContext YeniBaglam()
    {
        var veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False").Options);
        veriBaglamlari.Add(veriBaglami);
        return veriBaglami;
    }

    private static YetkiBilgisi YetkiOlustur(string? rol, string? kullaniciId = null)
    {
        var talepler = new List<Claim>();
        if (rol is not null) talepler.Add(new Claim(ClaimTypes.Role, rol));
        if (kullaniciId is not null) talepler.Add(new Claim(ClaimTypes.NameIdentifier, kullaniciId));
        var kimlikBilgisi = rol is null ? new ClaimsIdentity() : new ClaimsIdentity(talepler, "test");
        return new YetkiBilgisi(new TestHttpBaglamErisimcisi { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) } });
    }

    private RandevuServisi KullaniciOlarak(string? rol, string? kullaniciId = null, ApplicationDbContext? ozelVeriBaglami = null) =>
        new(ozelVeriBaglami ?? veriBaglami, YetkiOlustur(rol, kullaniciId));

    private RandevuServisi Uye1() => KullaniciOlarak(Roller.Uye, "m1");
    private RandevuServisi Yonetici() => KullaniciOlarak(Roller.Yonetici, "admin");

    private void VeriEkle()
    {
        foreach (var id in new[] { "admin", "vet1", "vet2", "vet3", "m1", "m2" })
            veriBaglami.Users.Add(new ApplicationUser { Id = id, UserName = id, Ad = id, Soyad = "Test" });

        var klinik = new Klinik { Ad = "Klinik", Adres = "Adres", Telefon = "0264 000 00 00" };
        foreach (var d in Enum.GetValues<DayOfWeek>())
            klinik.CalismaSaatleri.Add(new KlinikCalismaSaati
            {
                Gun = d, KapaliMi = d == DayOfWeek.Sunday,
                AcilisSaati = d == DayOfWeek.Sunday ? null : new TimeOnly(8, 0),
                KapanisSaati = d == DayOfWeek.Sunday ? null : new TimeOnly(18, 0)
            });
        veriBaglami.Klinikler.Add(klinik);

        var hizmet = new KlinikHizmeti { Ad = "Muayene", SureDakika = 30, Ucret = 250m };
        var diger = new KlinikHizmeti { Ad = "Cerrahi", SureDakika = 60, Ucret = 900m };
        veriBaglami.KlinikHizmetleri.AddRange(hizmet, diger);

        var genis = new Veteriner { KullaniciId = "vet1" };   // 07:00-19:00, Muayene verir
        var dar = new Veteriner { KullaniciId = "vet3" }; // 09:00-13:00, Muayene verir
        var hizmetsiz = new Veteriner { KullaniciId = "vet2" }; // Muayene vermez
        veriBaglami.Veterinerler.AddRange(genis, dar, hizmetsiz);
        foreach (var d in Enum.GetValues<DayOfWeek>())
        {
            veriBaglami.VeterinerMusaitlikleri.Add(new VeterinerMusaitligi { Veteriner = genis, Gun = d, BaslangicZamani = new(7, 0), BitisZamani = new(19, 0) });
            veriBaglami.VeterinerMusaitlikleri.Add(new VeterinerMusaitligi { Veteriner = dar, Gun = d, BaslangicZamani = new(9, 0), BitisZamani = new(13, 0) });
            veriBaglami.VeterinerMusaitlikleri.Add(new VeterinerMusaitligi { Veteriner = hizmetsiz, Gun = d, BaslangicZamani = new(9, 0), BitisZamani = new(13, 0) });
        }

        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { Veteriner = genis, KlinikHizmeti = hizmet });
        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { Veteriner = dar, KlinikHizmeti = hizmet });
        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { Veteriner = hizmetsiz, KlinikHizmeti = diger });

        var hayvan1 = new EvcilHayvan { SahipId = "m1", Ad = "Pamuk", Tur = "Kedi" };
        var hayvan2 = new EvcilHayvan { SahipId = "m2", Ad = "Boncuk", Tur = "Köpek" };
        var hayvan3 = new EvcilHayvan { SahipId = "m1", Ad = "Duman", Tur = "Kedi" };
        veriBaglami.EvcilHayvanlar.AddRange(hayvan1, hayvan2, hayvan3);
        veriBaglami.SaveChanges();

        hizmetId = hizmet.Id; digerHizmetId = diger.Id;
        genisVeterinerId = genis.Id; darVeterinerId = dar.Id;
        uyeHayvanId = hayvan1.Id; digerHayvanId = hayvan2.Id; ikinciHayvanId = hayvan3.Id;
    }

    private RandevuFormModeli Form(int saat, int dakika = 0, int? veterinerId = null, int? evcilHayvanId = null, int? hizmetKimligi = null) => new()
    {
        EvcilHayvanId = evcilHayvanId ?? uyeHayvanId, VeterinerId = veterinerId ?? genisVeterinerId, KlinikHizmetiId = hizmetKimligi ?? hizmetId,
        Tarih = day, Saat = new TimeOnly(saat, dakika)
    };

    private async Task<int> RandevuAlAsync(int saat, int dakika = 0, int? veterinerId = null, int? evcilHayvanId = null)
    {
        var form = Form(saat, dakika, veterinerId, evcilHayvanId);
        Assert.Null(await Uye1().KaydetAsync(form));
        return form.Id;
    }

    // ---- Oluşturma ----

    [Fact]
    public async Task Uye_randevusu_bitis_ve_ucreti_hesaplar_ve_beklemede_baslar()
    {
        var id = await RandevuAlAsync(10);
        var randevu = await veriBaglami.Randevular.AsNoTracking().SingleAsync(randevu => randevu.Id == id);
        Assert.Equal(RandevuDurumu.Beklemede, randevu.Durum);
        Assert.Equal(day.ToDateTime(new TimeOnly(10, 0)), randevu.BaslangicZamani);
        Assert.Equal(randevu.BaslangicZamani.AddMinutes(30), randevu.BitisZamani);
        Assert.Equal(30, randevu.SureDakika);
        Assert.Equal(250m, randevu.Ucret);
    }

    [Fact]
    public async Task Baskasinin_hayvani_veya_anonim_icin_randevu_reddedilir()
    {
        Assert.Equal(RandevuServisi.HayvanYetkiMesaji, await Uye1().KaydetAsync(Form(10, evcilHayvanId: digerHayvanId)));
        Assert.NotNull(await KullaniciOlarak(null).KaydetAsync(Form(10)));
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet1").KaydetAsync(Form(10)));
        Assert.Empty(veriBaglami.Randevular);
    }

    [Theory]
    [InlineData("date")]
    [InlineData("time")]
    [InlineData("pet")]
    [InlineData("vet")]
    public async Task Eksik_zorunlu_randevu_alanlari_reddedilir(string alan)
    {
        var form = Form(10);
        if (alan == "date") form.Tarih = null;
        if (alan == "time") form.Saat = null;
        if (alan == "pet") form.EvcilHayvanId = 0;
        if (alan == "vet") form.VeterinerId = 0;
        Assert.NotNull(await Uye1().KaydetAsync(form));
        Assert.Empty(veriBaglami.Randevular);
    }

    [Fact]
    public async Task Kimlik_dogrulamasiz_sahte_talepler_okuyamaz_yazamaz()
    {
        var id = await RandevuAlAsync(10);
        var kimlikBilgisi = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, Roller.Yonetici), new Claim(ClaimTypes.NameIdentifier, "admin")
        });
        var randevuServisi = new RandevuServisi(veriBaglami, new YetkiBilgisi(new TestHttpBaglamErisimcisi
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) }
        }));
        Assert.Empty(await randevuServisi.ListeGetirAsync());
        Assert.NotNull(await randevuServisi.KaydetAsync(Form(11)));
        Assert.NotNull(await randevuServisi.OnaylaAsync(id));
        Assert.NotNull(await randevuServisi.ReddetAsync(id));
        Assert.NotNull(await randevuServisi.TamamlaAsync(id));
        Assert.NotNull(await randevuServisi.IptalEtAsync(id));
        Assert.NotNull(await randevuServisi.SilAsync(id));
        Assert.Equal(RandevuDurumu.Beklemede, (await Uye1().GetirAsync(id))!.Durum);
    }

    [Fact]
    public async Task Yonetici_herhangi_bir_hayvan_icin_randevu_alabilir()
    {
        Assert.Null(await Yonetici().KaydetAsync(Form(10, evcilHayvanId: digerHayvanId)));
    }

    [Fact]
    public async Task Gecmis_zaman_reddedilir()
    {
        var form = Form(10);
        form.Tarih = DateOnly.FromDateTime(DateTime.Today).AddDays(-7);
        Assert.Equal(RandevuServisi.GecmisZamanMesaji, await Uye1().KaydetAsync(form));
        Assert.Empty(veriBaglami.Randevular);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Gecersiz_idler_dogrulamada_reddedilir(int id)
    {
        var form = Form(10);
        form.KlinikHizmetiId = id;
        Assert.NotNull(await Uye1().KaydetAsync(form));
    }

    [Fact]
    public async Task Veteriner_hizmeti_vermelidir()
    {
        var hizmetsizVeteriner = await veriBaglami.Veterinerler.AsNoTracking().SingleAsync(veteriner => veteriner.KullaniciId == "vet2");
        Assert.NotNull(await Uye1().KaydetAsync(Form(10, veterinerId: hizmetsizVeteriner.Id)));
        Assert.NotNull(await Uye1().KaydetAsync(Form(10, hizmetKimligi: digerHizmetId)));
        Assert.Empty(veriBaglami.Randevular);
    }

    // ---- Sınırlar ----

    [Theory]
    [InlineData(9, 0, true)]    // vet aralığının başı
    [InlineData(12, 30, true)]  // 13:00'da tam biter
    [InlineData(12, 45, false)] // 13:15'te biter, sığmaz
    [InlineData(8, 45, false)]  // vet henüz müsait değil
    public async Task Veteriner_musaitligi_tum_sureyi_kapsamalidir(int saat, int dakika, bool ok)
    {
        var hata = await Uye1().KaydetAsync(Form(saat, dakika, veterinerId: darVeterinerId));
        Assert.Equal(ok, hata is null);
    }

    [Theory]
    [InlineData(7, 30, false)]  // klinik 08:00'de açılır
    [InlineData(8, 0, true)]
    [InlineData(17, 30, true)]  // 18:00'de tam biter
    [InlineData(17, 45, false)] // 18:15'te biter
    public async Task Klinik_saatleri_tum_sureyi_kapsamalidir(int saat, int dakika, bool ok)
    {
        var hata = await Uye1().KaydetAsync(Form(saat, dakika));
        Assert.Equal(ok, hata is null);
    }

    [Fact]
    public async Task Kapali_klinik_gunu_reddedilir()
    {
        var form = Form(10);
        form.Tarih = day.AddDays(4); // Pazar
        Assert.Equal(DayOfWeek.Sunday, form.Tarih.Value.DayOfWeek);
        Assert.NotNull(await Uye1().KaydetAsync(form));
    }

    [Fact]
    public async Task Cakisma_reddedilir_ama_bitisik_saat_kabul_edilir()
    {
        await RandevuAlAsync(10);
        Assert.Equal(RandevuServisi.DoluMesaji, await KullaniciOlarak(Roller.Yonetici, "admin").KaydetAsync(Form(10, 15, evcilHayvanId: digerHayvanId)));
        Assert.Equal(RandevuServisi.DoluMesaji, await Yonetici().KaydetAsync(Form(9, 45, evcilHayvanId: digerHayvanId)));
        Assert.Null(await Yonetici().KaydetAsync(Form(10, 30, evcilHayvanId: digerHayvanId)));
        Assert.Null(await Yonetici().KaydetAsync(Form(9, 30, evcilHayvanId: ikinciHayvanId)));
    }

    [Fact]
    public async Task Ayni_hayvanin_farkli_veterinerlerde_cakisan_iki_randevusu_olamaz()
    {
        await RandevuAlAsync(10);
        Assert.NotNull(await Uye1().KaydetAsync(Form(10, 15, veterinerId: darVeterinerId)));
    }

    [Fact]
    public async Task Es_zamanli_istekler_yalnizca_bir_randevu_olusturur()
    {
        var birinciHizmet = KullaniciOlarak(Roller.Yonetici, "admin", YeniBaglam());
        var ikinciHizmet = KullaniciOlarak(Roller.Yonetici, "admin", YeniBaglam());
        using var hazir = new Barrier(2);
        var sonuclar = await Task.WhenAll(
            Task.Run(async () => { hazir.SignalAndWait(); return await birinciHizmet.KaydetAsync(Form(11)); }),
            Task.Run(async () => { hazir.SignalAndWait(); return await ikinciHizmet.KaydetAsync(Form(11, evcilHayvanId: digerHayvanId)); }));
        Assert.Equal(1, sonuclar.Count(r => r is null));
        Assert.Single(veriBaglami.Randevular);
    }

    [Fact]
    public async Task Randevu_aradan_gecmeden_tek_musaitlik_bloguna_sigmalidir()
    {
        var blok = await veriBaglami.VeterinerMusaitlikleri.SingleAsync(veterinerMusaitligi => veterinerMusaitligi.VeterinerId == darVeterinerId && veterinerMusaitligi.Gun == day.DayOfWeek);
        blok.BitisZamani = new TimeOnly(10, 0);
        veriBaglami.VeterinerMusaitlikleri.Add(new VeterinerMusaitligi
        {
            VeterinerId = darVeterinerId, Gun = day.DayOfWeek,
            BaslangicZamani = new TimeOnly(10, 15), BitisZamani = new TimeOnly(13, 0)
        });
        await veriBaglami.SaveChangesAsync();
        Assert.NotNull(await Uye1().KaydetAsync(Form(9, 45, veterinerId: darVeterinerId)));
        Assert.Null(await Uye1().KaydetAsync(Form(9, 30, veterinerId: darVeterinerId)));
        Assert.Null(await Uye1().KaydetAsync(Form(10, 15, veterinerId: darVeterinerId)));
    }

    [Fact]
    public async Task Saatler_kendi_hayvanini_ve_duzenlenebilir_gorunur_haric_tutmayi_gerektirir()
    {
        var id = await RandevuAlAsync(10);
        Assert.Empty(await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, digerHayvanId, day));
        Assert.Empty(await KullaniciOlarak(Roller.Uye, "m2").MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, digerHayvanId, day, id));
        Assert.Empty(await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, uyeHayvanId, day, int.MaxValue));
        Assert.Contains("10:00", await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, uyeHayvanId, day, id));
        await Yonetici().OnaylaAsync(id);
        Assert.Empty(await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, uyeHayvanId, day, id));
    }

    [Fact]
    public async Task Gecersiz_azami_tarih_ve_negatif_duzenleme_idsi_reddedilir()
    {
        var form = Form(10);
        form.Tarih = DateOnly.MaxValue;
        Assert.NotNull(await Uye1().KaydetAsync(form));
        Assert.Empty(await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, uyeHayvanId, DateOnly.MaxValue));
        form.Tarih = day;
        form.Id = -1;
        Assert.NotNull(await Uye1().KaydetAsync(form));
        Assert.Empty(veriBaglami.Randevular);
    }

    [Fact]
    public async Task Gecersiz_hizmet_suresi_saat_veya_randevu_uretmez()
    {
        var hizmet = await veriBaglami.KlinikHizmetleri.SingleAsync(klinikHizmeti => klinikHizmeti.Id == hizmetId);
        hizmet.SureDakika = 0;
        await veriBaglami.SaveChangesAsync();
        Assert.Empty(await Uye1().MusaitSaatleriGetirAsync(hizmetId, genisVeterinerId, uyeHayvanId, day));
        Assert.NotNull(await Uye1().KaydetAsync(Form(10)));
        Assert.Empty(veriBaglami.Randevular);
    }

    // ---- Güncelleme ----

    [Theory]
    [InlineData(8, 45, false)]
    [InlineData(9, 0, true)]
    [InlineData(12, 30, true)]
    [InlineData(12, 45, false)]
    public async Task Guncelleme_musaitlik_sinirlarinda_tum_sureyi_denetler(int saat, int dakika, bool izinli)
    {
        var id = await RandevuAlAsync(11, veterinerId: darVeterinerId);
        var form = Form(saat, dakika, veterinerId: darVeterinerId);
        form.Id = id;
        Assert.Equal(izinli, await Uye1().KaydetAsync(form) is null);
        var kaydedilen = (await Uye1().GetirAsync(id))!;
        Assert.Equal(izinli ? new TimeOnly(saat, dakika) : new TimeOnly(11, 0), TimeOnly.FromDateTime(kaydedilen.BaslangicZamani));
    }

    [Fact]
    public async Task Es_zamanli_guncellemeler_iki_randevuyu_ayni_saate_tasiyamaz()
    {
        var birinciId = await RandevuAlAsync(9);
        var ikinciId = await RandevuAlAsync(11, evcilHayvanId: ikinciHayvanId);
        var birinciForm = Form(10);
        birinciForm.Id = birinciId;
        var ikinciForm = Form(10, evcilHayvanId: ikinciHayvanId);
        ikinciForm.Id = ikinciId;
        var birinciHizmet = KullaniciOlarak(Roller.Uye, "m1", YeniBaglam());
        var ikinciHizmet = KullaniciOlarak(Roller.Uye, "m1", YeniBaglam());
        using var hazir = new Barrier(2);
        var sonuclar = await Task.WhenAll(
            Task.Run(async () => { hazir.SignalAndWait(); return await birinciHizmet.KaydetAsync(birinciForm); }),
            Task.Run(async () => { hazir.SignalAndWait(); return await ikinciHizmet.KaydetAsync(ikinciForm); }));
        Assert.Equal(1, sonuclar.Count(r => r is null));
        Assert.Equal(1, await veriBaglami.Randevular.CountAsync(randevu => randevu.BaslangicZamani == day.ToDateTime(new TimeOnly(10, 0))));
        Assert.Equal(2, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Sahip_bekleyen_randevuyu_guncelleyip_ayni_saati_yeniden_kaydedebilir()
    {
        var id = await RandevuAlAsync(10);
        var form = Form(10); form.Id = id;
        Assert.Null(await Uye1().KaydetAsync(form)); // kendi saatiyle çakışmaz
        form.Saat = new TimeOnly(14, 0);
        Assert.Null(await Uye1().KaydetAsync(form));
        Assert.Equal(14, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).BaslangicZamani.Hour);
    }

    [Fact]
    public async Task Guncelleme_ayni_hizmette_kayitli_ucret_ve_sureyi_korur()
    {
        var id = await RandevuAlAsync(10);
        var hizmet = await veriBaglami.KlinikHizmetleri.SingleAsync(klinikHizmeti => klinikHizmeti.Id == hizmetId);
        hizmet.Ucret = 999m;
        hizmet.SureDakika = 60;
        await veriBaglami.SaveChangesAsync();
        var form = Form(11); form.Id = id;
        Assert.Null(await Uye1().KaydetAsync(form));
        Assert.Equal(250m, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).Ucret);
        var randevu = await veriBaglami.Randevular.AsNoTracking().SingleAsync();
        Assert.Equal(30, randevu.SureDakika);
        Assert.Equal(randevu.BaslangicZamani.AddMinutes(30), randevu.BitisZamani);
    }

    [Fact]
    public async Task Cakismaya_veya_baska_uye_tarafindan_guncelleme_reddedilir()
    {
        var birinci = await RandevuAlAsync(10);
        await RandevuAlAsync(11, evcilHayvanId: ikinciHayvanId);
        var form = Form(11); form.Id = birinci;
        Assert.Equal(RandevuServisi.DoluMesaji, await Uye1().KaydetAsync(form));
        form.Saat = new TimeOnly(15, 0);
        Assert.NotNull(await KullaniciOlarak(Roller.Uye, "m2").KaydetAsync(form));
        Assert.Equal(10, (await veriBaglami.Randevular.AsNoTracking().SingleAsync(randevu => randevu.Id == birinci)).BaslangicZamani.Hour);
    }

    [Fact]
    public async Task Onayli_randevu_uye_tarafindan_duzenlenemez()
    {
        var id = await RandevuAlAsync(10);
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").OnaylaAsync(id));
        var form = Form(12); form.Id = id;
        Assert.NotNull(await Uye1().KaydetAsync(form));
    }

    [Fact]
    public async Task Hizmet_degisikligi_sure_ucret_ve_bitisi_yeniden_hesaplar_ve_tum_araligi_denetler()
    {
        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { VeterinerId = darVeterinerId, KlinikHizmetiId = digerHizmetId });
        await veriBaglami.SaveChangesAsync();
        var id = await RandevuAlAsync(11, veterinerId: darVeterinerId);
        var form = Form(12, 30, veterinerId: darVeterinerId, hizmetKimligi: digerHizmetId);
        form.Id = id;
        Assert.NotNull(await Uye1().KaydetAsync(form)); // 60 dakika 13:00 sınırını aşar.
        Assert.Equal(hizmetId, (await Uye1().GetirAsync(id))!.KlinikHizmetiId);
        form.Saat = new TimeOnly(12, 0);
        Assert.Null(await Uye1().KaydetAsync(form));
        var kaydedilen = (await Uye1().GetirAsync(id))!;
        Assert.Equal(60, kaydedilen.SureDakika);
        Assert.Equal(900m, kaydedilen.Ucret);
        Assert.Equal(day.ToDateTime(new TimeOnly(13, 0)), kaydedilen.BitisZamani);
    }

    [Fact]
    public async Task Gecmisteki_bekleyen_kayit_gelecege_tasinamaz()
    {
        var id = await RandevuAlAsync(10);
        var randevu = await veriBaglami.Randevular.SingleAsync(randevu => randevu.Id == id);
        randevu.BaslangicZamani = DateTime.Now.AddDays(-2);
        randevu.BitisZamani = randevu.BaslangicZamani.AddMinutes(30);
        await veriBaglami.SaveChangesAsync();
        var form = Form(11);
        form.Id = id;
        Assert.Null(await Uye1().FormGetirAsync(id));
        Assert.NotNull(await Yonetici().KaydetAsync(form));
        Assert.True((await Uye1().GetirAsync(id))!.BaslangicZamani < DateTime.Now);
    }

    [Fact]
    public async Task Eski_takipli_durum_baska_istegin_onayini_ezemez()
    {
        var id = await RandevuAlAsync(10); // db bağlamında beklemede olarak izleniyor.
        Assert.Null(await KullaniciOlarak(Roller.Yonetici, "admin", YeniBaglam()).OnaylaAsync(id));
        var form = Form(11);
        form.Id = id;
        Assert.NotNull(await Uye1().KaydetAsync(form));
        Assert.Equal(RandevuDurumu.Onaylandi, (await Uye1().GetirAsync(id))!.Durum);
        Assert.Equal(10, (await Uye1().GetirAsync(id))!.BaslangicZamani.Hour);
    }

    [Fact]
    public async Task Hayvani_baskasinin_hayvanina_cevirmek_degisiklik_yapmadan_reddedilir()
    {
        var id = await RandevuAlAsync(10);
        var form = Form(11, evcilHayvanId: digerHayvanId);
        form.Id = id;
        Assert.Equal(RandevuServisi.HayvanYetkiMesaji, await Uye1().KaydetAsync(form));
        Assert.Equal(uyeHayvanId, (await Uye1().GetirAsync(id))!.EvcilHayvanId);
    }

    // ---- Durum geçişleri ----

    [Fact]
    public async Task Yalnizca_yonetici_veya_ilgili_veteriner_onaylayabilir_ya_da_reddedebilir()
    {
        var id = await RandevuAlAsync(10);
        Assert.NotNull(await Uye1().OnaylaAsync(id));
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet3").OnaylaAsync(id)); // ilgisiz hekim
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet3").ReddetAsync(id));
        Assert.Equal(RandevuDurumu.Beklemede, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).Durum);
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").OnaylaAsync(id));
    }

    [Fact]
    public async Task Gecersiz_durum_gecisleri_reddedilir()
    {
        var id = await RandevuAlAsync(10);
        Assert.Null(await Yonetici().ReddetAsync(id));
        Assert.NotNull(await Yonetici().OnaylaAsync(id));   // reddedilen onaylanamaz
        Assert.NotNull(await Yonetici().TamamlaAsync(id));
        Assert.NotNull(await Uye1().IptalEtAsync(id));  // reddedilen iptal edilemez
    }

    [Fact]
    public async Task Tamamlama_onayli_ve_baslamis_randevu_gerektirir()
    {
        var id = await RandevuAlAsync(10);
        Assert.NotNull(await Yonetici().TamamlaAsync(id));               // beklemede
        Assert.Null(await Yonetici().OnaylaAsync(id));
        Assert.NotNull(await Yonetici().TamamlaAsync(id));               // zamanı gelmedi
    }

    [Fact]
    public async Task Uye_kendi_gelecek_randevusunu_iptal_eder_ve_saat_bosalir()
    {
        var id = await RandevuAlAsync(10);
        Assert.NotNull(await KullaniciOlarak(Roller.Uye, "m2").IptalEtAsync(id)); // başkasının randevusu
        Assert.Null(await Uye1().IptalEtAsync(id));
        Assert.Equal(RandevuDurumu.IptalEdildi, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).Durum);
        Assert.Null(await Yonetici().KaydetAsync(Form(10, evcilHayvanId: digerHayvanId)));
        Assert.NotNull(await Uye1().IptalEtAsync(id)); // zaten iptal
    }

    [Fact]
    public async Task Gecmis_kayitlar_korunur()
    {
        var gecmis = DateTime.Now.AddDays(-3);
        veriBaglami.Randevular.Add(new Randevu
        {
            EvcilHayvanId = uyeHayvanId, VeterinerId = genisVeterinerId, KlinikHizmetiId = hizmetId,
            BaslangicZamani = gecmis, BitisZamani = gecmis.AddMinutes(30), SureDakika = 30, Ucret = 250m, Durum = RandevuDurumu.Onaylandi
        });
        await veriBaglami.SaveChangesAsync();
        var id = veriBaglami.Randevular.Single().Id;

        Assert.NotNull(await Uye1().IptalEtAsync(id));  // geçmiş iptal edilemez
        Assert.NotNull(await Yonetici().SilAsync(id));    // geçmiş silinemez
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").TamamlaAsync(id));
        Assert.Equal(RandevuDurumu.Tamamlandi, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).Durum);
    }

    [Fact]
    public async Task Onay_hizmeti_ve_guncel_takvimi_yeniden_denetler()
    {
        var id = await RandevuAlAsync(10, veterinerId: darVeterinerId);
        var blok = await veriBaglami.VeterinerMusaitlikleri.SingleAsync(veterinerMusaitligi => veterinerMusaitligi.VeterinerId == darVeterinerId && veterinerMusaitligi.Gun == day.DayOfWeek);
        blok.BitisZamani = new TimeOnly(10, 15);
        await veriBaglami.SaveChangesAsync();
        Assert.NotNull(await Yonetici().OnaylaAsync(id));
        blok.BitisZamani = new TimeOnly(13, 0);
        var baglanti = await veriBaglami.VeterinerHizmetleri.SingleAsync(veterinerHizmeti => veterinerHizmeti.VeterinerId == darVeterinerId && veterinerHizmeti.KlinikHizmetiId == hizmetId);
        veriBaglami.VeterinerHizmetleri.Remove(baglanti);
        await veriBaglami.SaveChangesAsync();
        Assert.NotNull(await Yonetici().OnaylaAsync(id));
        Assert.Equal(RandevuDurumu.Beklemede, (await Uye1().GetirAsync(id))!.Durum);
    }

    [Fact]
    public async Task Suren_randevu_bitmeden_tamamlanamaz()
    {
        var id = await RandevuAlAsync(10);
        var randevu = await veriBaglami.Randevular.SingleAsync(randevu => randevu.Id == id);
        randevu.BaslangicZamani = DateTime.Now.AddMinutes(-5);
        randevu.BitisZamani = randevu.BaslangicZamani.AddMinutes(30);
        randevu.Durum = RandevuDurumu.Onaylandi;
        await veriBaglami.SaveChangesAsync();
        Assert.NotNull(await Yonetici().TamamlaAsync(id));
        Assert.NotNull(await Uye1().IptalEtAsync(id));
        Assert.Equal(RandevuDurumu.Onaylandi, (await Uye1().GetirAsync(id))!.Durum);
    }

    [Fact]
    public async Task Sahip_onayli_randevuyu_iptal_edebilir_ilgili_veteriner_edemez()
    {
        var id = await RandevuAlAsync(10);
        Assert.Null(await Yonetici().OnaylaAsync(id));
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet1").IptalEtAsync(id));
        Assert.Null(await Uye1().IptalEtAsync(id));
        Assert.NotNull(await Yonetici().OnaylaAsync(id));
        Assert.NotNull(await Yonetici().TamamlaAsync(id));
    }

    [Fact]
    public async Task Red_saati_bosaltir_ve_reddedilen_kaydi_korur()
    {
        var id = await RandevuAlAsync(10);
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").ReddetAsync(id));
        Assert.Null(await Uye1().KaydetAsync(Form(10)));
        Assert.Equal(2, await veriBaglami.Randevular.CountAsync());
        Assert.Equal(RandevuDurumu.Reddedildi, (await Uye1().GetirAsync(id))!.Durum);
    }

    [Fact]
    public async Task Eski_baglam_iptal_edileni_onaylayamaz_onayli_kaydi_silemez()
    {
        var id = await RandevuAlAsync(10);
        Assert.Null(await KullaniciOlarak(Roller.Uye, "m1", YeniBaglam()).IptalEtAsync(id));
        Assert.NotNull(await Yonetici().OnaylaAsync(id));
        var onayliId = await RandevuAlAsync(11);
        Assert.Null(await KullaniciOlarak(Roller.Yonetici, "admin", YeniBaglam()).OnaylaAsync(onayliId));
        Assert.NotNull(await Yonetici().SilAsync(onayliId));
        Assert.Equal(RandevuDurumu.IptalEdildi, (await Yonetici().GetirAsync(id))!.Durum);
        Assert.Equal(RandevuDurumu.Onaylandi, (await Yonetici().GetirAsync(onayliId))!.Durum);
    }

    [Fact]
    public async Task Muayene_notu_gelecekteki_bekleyen_kaydin_silinmesini_bile_engeller()
    {
        var id = await RandevuAlAsync(10);
        veriBaglami.MuayeneNotlari.Add(new MuayeneNotu { RandevuId = id, NotMetni = "Korunacak not" });
        await veriBaglami.SaveChangesAsync();
        Assert.NotNull(await Yonetici().SilAsync(id));
        Assert.Single(veriBaglami.MuayeneNotlari);
        Assert.NotNull(await Yonetici().GetirAsync(id));
    }

    // ---- Okuma ve silme ----

    [Fact]
    public async Task Kullanicilar_yalnizca_kendi_randevularini_gorur()
    {
        var id = await RandevuAlAsync(10);
        Assert.Single(await Uye1().ListeGetirAsync());
        Assert.Empty(await KullaniciOlarak(Roller.Uye, "m2").ListeGetirAsync());
        Assert.Null(await KullaniciOlarak(Roller.Uye, "m2").GetirAsync(id));
        Assert.Single(await KullaniciOlarak(Roller.Veteriner, "vet1").ListeGetirAsync());
        Assert.Empty(await KullaniciOlarak(Roller.Veteriner, "vet3").ListeGetirAsync());
        Assert.Single(await Yonetici().ListeGetirAsync());
        Assert.Empty(await KullaniciOlarak(null).ListeGetirAsync());
    }

    [Fact]
    public async Task Yalnizca_yonetici_bekleyen_gelecek_randevulari_siler()
    {
        var id = await RandevuAlAsync(10);
        Assert.NotNull(await Uye1().SilAsync(id));
        Assert.Single(veriBaglami.Randevular);
        Assert.Null(await Yonetici().SilAsync(id));
        Assert.Empty(veriBaglami.Randevular.AsNoTracking());

        var onayli = await RandevuAlAsync(10);
        await Yonetici().OnaylaAsync(onayli);
        Assert.NotNull(await Yonetici().SilAsync(onayli));
    }

    [Fact]
    public async Task Saat_listesi_ayni_kurallari_izler()
    {
        await RandevuAlAsync(9, veterinerId: darVeterinerId);
        var saatler = await Uye1().MusaitSaatleriGetirAsync(hizmetId, darVeterinerId, uyeHayvanId, day);
        Assert.DoesNotContain("09:00", saatler);
        Assert.DoesNotContain("09:15", saatler);
        Assert.Contains("09:30", saatler);
        Assert.Contains("12:30", saatler);
        Assert.DoesNotContain("12:45", saatler);
    }
}
