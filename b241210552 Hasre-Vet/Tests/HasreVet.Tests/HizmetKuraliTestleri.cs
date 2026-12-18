using System.Security.Claims;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HasreVet.Tests;

// Her test kendi geçici SQLite veritabanını (bellek içi) kullanır; gerçek veritabanına dokunulmaz.
public sealed class HizmetKuraliTestleri : IDisposable
{
    private readonly SqliteConnection baglanti = new("DataSource=:memory:");
    private readonly ApplicationDbContext veriBaglami;

    public HizmetKuraliTestleri()
    {
        baglanti.Open();
        veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(baglanti).Options);
        veriBaglami.Database.Migrate();
    }

    public void Dispose()
    {
        veriBaglami.Dispose();
        baglanti.Dispose();
    }

    private static YetkiBilgisi YetkiOlustur(string? rol)
    {
        var kimlikBilgisi = rol is null ? new ClaimsIdentity() : new ClaimsIdentity([new Claim(ClaimTypes.Role, rol)], "test");
        return new YetkiBilgisi(new TestHttpBaglamErisimcisi { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) } });
    }

    private static HizmetFormModeli GecerliHizmet() =>
        new() { Ad = "Test Hizmet", SureDakika = 30, Ucret = 100m };

    [Fact]
    public async Task Yonetici_olmayan_icin_hizmet_kaydi_reddedilir()
    {
        var hizmetKatalogServisi = new HizmetKatalogServisi(veriBaglami, YetkiOlustur(Roller.Uye));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await hizmetKatalogServisi.KaydetAsync(GecerliHizmet()));
        Assert.Empty(veriBaglami.KlinikHizmetleri);
    }

    [Theory]
    [InlineData(4, 100)]
    [InlineData(481, 100)]
    [InlineData(30, -1)]
    public async Task Hizmet_kaydi_gecersiz_sure_veya_ucreti_reddeder(int sure, int ucret)
    {
        var hizmetKatalogServisi = new HizmetKatalogServisi(veriBaglami, YetkiOlustur(Roller.Yonetici));
        var model = GecerliHizmet();
        model.SureDakika = sure;
        model.Ucret = ucret;
        Assert.NotNull(await hizmetKatalogServisi.KaydetAsync(model));
        Assert.Empty(veriBaglami.KlinikHizmetleri);
    }

    [Fact]
    public async Task Yonetici_icin_hizmet_kaydi_calisir()
    {
        var hizmetKatalogServisi = new HizmetKatalogServisi(veriBaglami, YetkiOlustur(Roller.Yonetici));
        Assert.Null(await hizmetKatalogServisi.KaydetAsync(GecerliHizmet()));
        Assert.Single(veriBaglami.KlinikHizmetleri);
    }

    [Fact]
    public async Task Anonim_icin_uzmanlik_kaydi_reddedilir()
    {
        var uzmanlikServisi = new UzmanlikServisi(veriBaglami, YetkiOlustur(null));
        Assert.NotNull(await uzmanlikServisi.KaydetAsync(new UzmanlikFormModeli { Ad = "Dahiliye" }));
        Assert.Empty(veriBaglami.Uzmanliklar);
    }

    [Fact]
    public async Task Klinik_ayarlari_gecersiz_gun_degerlerini_reddeder()
    {
        var klinikServisi = new KlinikServisi(veriBaglami, YetkiOlustur(Roller.Yonetici));
        var model = new KlinikAyarlariFormModeli { Ad = "Klinik", Adres = "Adres", Telefon = "0264 000 00 00" };
        for (var i = 0; i < 7; i++)
        {
            model.Gunler.Add(new GunSaatiFormModeli { Gun = (DayOfWeek)(i + 10), KapaliMi = true });
        }

        Assert.NotNull(await klinikServisi.AyarlariKaydetAsync(model));
        Assert.Empty(veriBaglami.Klinikler);
    }

    [Fact]
    public async Task Klinik_ayarlari_acilistan_once_kapanisi_reddeder()
    {
        var klinikServisi = new KlinikServisi(veriBaglami, YetkiOlustur(Roller.Yonetici));
        var model = new KlinikAyarlariFormModeli { Ad = "Klinik", Adres = "Adres", Telefon = "0264 000 00 00" };
        foreach (var gun in Enum.GetValues<DayOfWeek>())
        {
            model.Gunler.Add(new GunSaatiFormModeli { Gun = gun, AcilisSaati = new TimeOnly(18, 0), KapanisSaati = new TimeOnly(9, 0) });
        }

        Assert.NotNull(await klinikServisi.AyarlariKaydetAsync(model));
        Assert.Empty(veriBaglami.Klinikler);
    }

    [Fact]
    public async Task Gecerli_basliga_sahip_ama_bozuk_govdeli_fotograf_reddedilir()
    {
        // PNG imzası var ama IHDR/IEND yapısı ve boyutu yok.
        byte[] veri = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
        var dosya = new FormFile(new MemoryStream(veri), 0, veri.Length, "Fotograf", "fake.png");
        var depo = new FotografDeposu(null!);
        Assert.NotNull(await depo.DogrulaAsync(dosya));
    }

    [Fact]
    public async Task Gecerli_piksel_verili_png_kabul_edilir_bozuk_piksel_verisi_reddedilir()
    {
        var gecerli = PngOlustur(100, 100, new byte[100 * 101]);
        Assert.Null(await new FotografDeposu(null!).DogrulaAsync(DosyayaYaz(gecerli)));

        var kisaVeri = PngOlustur(100, 100, new byte[50]);
        Assert.NotNull(await new FotografDeposu(null!).DogrulaAsync(DosyayaYaz(kisaVeri)));

        var cop = PngOlustur(100, 100, null);
        Assert.NotNull(await new FotografDeposu(null!).DogrulaAsync(DosyayaYaz(cop)));
    }

    private static FormFile DosyayaYaz(byte[] veri) =>
        new(new MemoryStream(veri), 0, veri.Length, "Fotograf", "test.png");

    // raw null ise zlib olmayan rastgele bayt yazılır.
    private static byte[] PngOlustur(int genislik, int yukseklik, byte[]? ham)
    {
        byte[] idatVerisi;
        if (ham is null)
        {
            idatVerisi = [1, 2, 3, 4, 5, 6, 7, 8];
        }
        else
        {
            var paketlenmis = new MemoryStream();
            using (var zlibVerisi = new System.IO.Compression.ZLibStream(paketlenmis, System.IO.Compression.CompressionLevel.Fastest, true))
            {
                zlibVerisi.Write(ham);
            }
            idatVerisi = paketlenmis.ToArray();
        }

        var baslik = new byte[13];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(baslik.AsSpan(0, 4), (uint)genislik);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(baslik.AsSpan(4, 4), (uint)yukseklik);
        baslik[8] = 8; // bit derinliği; renk tipi 0 = gri tonlama

        var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        BlokYaz(png, "IHDR"u8.ToArray(), baslik);
        BlokYaz(png, "IDAT"u8.ToArray(), idatVerisi);
        BlokYaz(png, "IEND"u8.ToArray(), []);
        return png.ToArray();
    }

    private static void BlokYaz(Stream akis, byte[] tur, byte[] govde)
    {
        var sayi = new byte[4];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(sayi, (uint)govde.Length);
        akis.Write(sayi);
        akis.Write(tur);
        akis.Write(govde);

        uint crc = 0xFFFFFFFF;
        foreach (var deger in tur.Concat(govde))
        {
            crc ^= deger;
            for (var bitDegeri = 0; bitDegeri < 8; bitDegeri++)
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0u);
        }
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(sayi, ~crc);
        akis.Write(sayi);
    }

    private VeterinerYonetimServisi Veterinerler(string rol = Roller.Yonetici) =>
        new(veriBaglami, null!, new FotografDeposu(null!), YetkiOlustur(rol));

    private async Task<Veteriner> TakvimEkleAsync()
    {
        var veteriner = new Veteriner { Kullanici = new ApplicationUser { UserName = "vet@test.example", Ad = "Test", Soyad = "Vet" } };
        veriBaglami.Veterinerler.Add(veteriner);
        veriBaglami.Klinikler.Add(new Klinik { Ad = "Test", Adres = "Adres", Telefon = "0264 000 00 00",
            CalismaSaatleri = Enum.GetValues<DayOfWeek>().Select(d => new KlinikCalismaSaati {
                Gun = d, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0)
            }).ToList() });
        await veriBaglami.SaveChangesAsync();
        return veteriner;
    }

    private async Task<Randevu> RandevuEkleAsync(Veteriner veteriner, RandevuDurumu durum, DateTime baslangic, decimal ucret = 125m)
    {
        var randevu = new Randevu {
            VeterinerId = veteriner.Id, EvcilHayvan = new EvcilHayvan { Ad = "Test", Tur = "Kedi", SahipId = veteriner.KullaniciId },
            KlinikHizmeti = new KlinikHizmeti { Ad = Guid.NewGuid().ToString(), SureDakika = 30, Ucret = 999m },
            BaslangicZamani = baslangic, BitisZamani = baslangic.AddMinutes(30), SureDakika = 30, Ucret = ucret, Durum = durum
        };
        veriBaglami.Randevular.Add(randevu);
        await veriBaglami.SaveChangesAsync();
        return randevu;
    }

    [Fact]
    public async Task Musaitlik_cakismayi_reddeder_bitisik_araligi_kabul_eder()
    {
        var veteriner = await TakvimEkleAsync();
        var veterinerYonetimServisi = Veterinerler();
        Assert.Null(await veterinerYonetimServisi.MusaitlikKaydetAsync(new() { VeterinerId = veteriner.Id, Gun = DayOfWeek.Monday, BaslangicZamani = new(9, 0), BitisZamani = new(12, 0) }));
        Assert.NotNull(await veterinerYonetimServisi.MusaitlikKaydetAsync(new() { VeterinerId = veteriner.Id, Gun = DayOfWeek.Monday, BaslangicZamani = new(11, 0), BitisZamani = new(13, 0) }));
        Assert.Null(await veterinerYonetimServisi.MusaitlikKaydetAsync(new() { VeterinerId = veteriner.Id, Gun = DayOfWeek.Monday, BaslangicZamani = new(12, 0), BitisZamani = new(13, 0) }));
        Assert.Equal(2, await veriBaglami.VeterinerMusaitlikleri.CountAsync());
    }

    [Fact]
    public async Task Musaitlik_klinik_saati_disini_ve_yonetici_olmayan_yazmayi_reddeder()
    {
        var veteriner = await TakvimEkleAsync();
        var model = new MusaitlikFormModeli { VeterinerId = veteriner.Id, Gun = DayOfWeek.Monday, BaslangicZamani = new(8, 0), BitisZamani = new(10, 0) };
        Assert.NotNull(await Veterinerler().MusaitlikKaydetAsync(model));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await Veterinerler(Roller.Veteriner).MusaitlikKaydetAsync(model));
        Assert.Empty(veriBaglami.VeterinerMusaitlikleri);
    }

    [Fact]
    public async Task Gelecek_randevu_takvimin_daralmasini_silinmesini_ve_gecmis_silmeyi_engeller()
    {
        var veteriner = await TakvimEkleAsync();
        var baslangic = DateTime.Today.AddDays(7).AddHours(10);
        var randevu = await RandevuEkleAsync(veteriner, RandevuDurumu.Onaylandi, baslangic);
        var veterinerYonetimServisi = Veterinerler();
        Assert.Null(await veterinerYonetimServisi.MusaitlikKaydetAsync(new() { VeterinerId = veteriner.Id, Gun = baslangic.DayOfWeek, BaslangicZamani = new(9, 0), BitisZamani = new(18, 0) }));
        var saat = await veriBaglami.VeterinerMusaitlikleri.SingleAsync();
        Assert.NotNull(await veterinerYonetimServisi.MusaitlikKaydetAsync(new() { Id = saat.Id, VeterinerId = veteriner.Id, Gun = baslangic.DayOfWeek, BaslangicZamani = new(12, 0), BitisZamani = new(18, 0) }));
        Assert.NotNull(await veterinerYonetimServisi.MusaitlikSilAsync(veteriner.Id, saat.Id));
        Assert.NotNull(await veterinerYonetimServisi.SilAsync(veteriner.Id));
        Assert.NotNull(await new HizmetKatalogServisi(veriBaglami, YetkiOlustur(Roller.Yonetici)).SilAsync(randevu.KlinikHizmetiId));
        Assert.Single(veriBaglami.Randevular);
    }

    [Fact]
    public async Task Klinik_saatleri_musaitliksiz_gelecek_randevulari_korur()
    {
        var veteriner = await TakvimEkleAsync();
        await RandevuEkleAsync(veteriner, RandevuDurumu.Beklemede, DateTime.Today.AddDays(7).AddHours(10));
        var klinikServisi = new KlinikServisi(veriBaglami, YetkiOlustur(Roller.Yonetici));
        var model = await klinikServisi.AyarlariGetirAsync();
        foreach (var gun in model.Gunler) gun.KapaliMi = true;
        Assert.NotNull(await klinikServisi.AyarlariKaydetAsync(model));
        Assert.All(await veriBaglami.KlinikCalismaSaatleri.ToListAsync(), klinikCalismaSaati => Assert.False(klinikCalismaSaati.KapaliMi));
    }

    [Fact]
    public async Task Panel_yalnizca_tamamlanan_aylik_kayitli_ucretleri_sayar()
    {
        var veteriner = await TakvimEkleAsync();
        var ay = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, ay.AddHours(10), 125m);
        await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, ay.AddDays(1).AddHours(10), 75m);
        await RandevuEkleAsync(veteriner, RandevuDurumu.Beklemede, ay.AddDays(2).AddHours(10), 600m);
        await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, ay.AddDays(-1).AddHours(10), 900m);
        var yonetimPaneli = (await new YonetimPaneliServisi(veriBaglami, YetkiOlustur(Roller.Yonetici)).GetirAsync())!;
        Assert.Equal(200m, yonetimPaneli.AylikGelir);
        Assert.Equal(1, yonetimPaneli.VeterinerSayisi);
        Assert.Equal(4, yonetimPaneli.EvcilHayvanSayisi);
        Assert.Equal(1, yonetimPaneli.BekleyenSayisi);
    }

    [Fact]
    public async Task Veteriner_kimligi_ilk_sifre_secimleri_guncelleme_ve_silme()
    {
        var hizmetler = new ServiceCollection();
        hizmetler.AddLogging();
        hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
        hizmetler.AddSingleton(veriBaglami);
        hizmetler.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        using var saglayici = hizmetler.BuildServiceProvider();
        var kullanicilar = saglayici.GetRequiredService<UserManager<ApplicationUser>>();
        var roller = saglayici.GetRequiredService<RoleManager<IdentityRole>>();
        Assert.True((await roller.CreateAsync(new IdentityRole(Roller.Veteriner))).Succeeded);
        var kullanici = new ApplicationUser { UserName = "demo@test.example", Email = "demo@test.example", Ad = "Demo", Soyad = "Vet" };
        Assert.True((await kullanicilar.CreateAsync(kullanici)).Succeeded);
        var veteriner = new Veteriner { KullaniciId = kullanici.Id };
        veriBaglami.Veterinerler.Add(veteriner);
        veriBaglami.Uzmanliklar.AddRange(new Uzmanlik { Ad = "Cerrahi" }, new Uzmanlik { Ad = "Dahiliye" });
        veriBaglami.KlinikHizmetleri.AddRange(new KlinikHizmeti { Ad = "Muayene", SureDakika = 30 }, new KlinikHizmeti { Ad = "Aşı", SureDakika = 15 });
        await veriBaglami.SaveChangesAsync();
        var veterinerYonetimServisi = new VeterinerYonetimServisi(veriBaglami, kullanicilar, new FotografDeposu(null!), YetkiOlustur(Roller.Yonetici));
        var model = (await veterinerYonetimServisi.FormGetirAsync(veteriner.Id))!;
        model.TelefonNumarasi = "0264 000 00 00";
        model.Sifre = model.SifreTekrari = "Test!12345";
        model.UzmanlikIdleri = await veriBaglami.Uzmanliklar.Select(uzmanlik => uzmanlik.Id).ToListAsync();
        model.HizmetIdleri = await veriBaglami.KlinikHizmetleri.Select(klinikHizmeti => klinikHizmeti.Id).ToListAsync();
        Assert.Null(await veterinerYonetimServisi.KaydetAsync(model));
        Assert.True(await kullanicilar.CheckPasswordAsync(kullanici, "Test!12345"));
        Assert.True(await kullanicilar.IsInRoleAsync(kullanici, Roller.Veteriner));
        Assert.Equal(2, veteriner.Uzmanliklar.Count);
        Assert.Equal(2, veteriner.VeterinerHizmetleri.Count);
        Assert.True((await roller.CreateAsync(new IdentityRole(Roller.Yonetici))).Succeeded);
        Assert.True((await kullanicilar.AddToRoleAsync(kullanici, Roller.Yonetici)).Succeeded);
        Assert.NotNull(await veterinerYonetimServisi.SilAsync(veteriner.Id));
        Assert.Single(veriBaglami.Veterinerler);
        Assert.NotNull(await kullanicilar.FindByIdAsync(kullanici.Id));
        Assert.True((await kullanicilar.RemoveFromRoleAsync(kullanici, Roller.Yonetici)).Succeeded);
        Assert.Null(await veterinerYonetimServisi.SilAsync(veteriner.Id));
        Assert.Empty(veriBaglami.Veterinerler);
        Assert.Null(await kullanicilar.FindByIdAsync(kullanici.Id));

        model.Id = 0;
        model.Eposta = "new@test.example";
        Assert.Null(await veterinerYonetimServisi.KaydetAsync(model));
        var olusturulan = await veriBaglami.Veterinerler.Include(veteriner => veteriner.Kullanici).SingleAsync();
        Assert.True(await kullanicilar.CheckPasswordAsync(olusturulan.Kullanici!, model.Sifre!));
        Assert.True(await kullanicilar.IsInRoleAsync(olusturulan.Kullanici!, Roller.Veteriner));
        Assert.Equal(2, olusturulan.Uzmanliklar.Count);
        Assert.Equal(2, olusturulan.VeterinerHizmetleri.Count);
    }

    [Fact]
    public async Task Hizmet_dogrulamasi_mvc_disinda_da_gecerlidir()
    {
        var model = GecerliHizmet();
        model.Aciklama = new string('x', 501);
        Assert.NotNull(await new HizmetKatalogServisi(veriBaglami, YetkiOlustur(Roller.Yonetici)).KaydetAsync(model));
        Assert.Empty(veriBaglami.KlinikHizmetleri);
    }

    [Fact]
    public async Task Bos_secim_listeleri_mvc_disinda_reddedilir()
    {
        var klinik = new KlinikAyarlariFormModeli {
            Ad = "Test", Adres = "Adres", Telefon = "0264 000 00 00", Gunler = null!
        };
        Assert.NotNull(await new KlinikServisi(veriBaglami, YetkiOlustur(Roller.Yonetici)).AyarlariKaydetAsync(klinik));
        var veteriner = new VeterinerFormModeli {
            Ad = "Test", Soyad = "Vet", Eposta = "vet@test.example",
            TelefonNumarasi = "0264 000 00 00", UzmanlikIdleri = null!, HizmetIdleri = null!
        };
        Assert.NotNull(await Veterinerler().KaydetAsync(veteriner));
        Assert.Empty(veriBaglami.Klinikler);
        Assert.Empty(veriBaglami.Veterinerler);
    }

    private static YetkiBilgisi KullaniciIcinYetkiOlustur(string rol, string kullaniciId)
    {
        var kimlikBilgisi = new ClaimsIdentity([new Claim(ClaimTypes.Role, rol), new Claim(ClaimTypes.NameIdentifier, kullaniciId)], "test");
        return new YetkiBilgisi(new TestHttpBaglamErisimcisi { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) } });
    }

    private async Task<ApplicationUser> KullaniciEkleAsync(string ad)
    {
        var kullanici = new ApplicationUser { UserName = ad + "@test.example", Ad = ad, Soyad = "Test" };
        veriBaglami.Users.Add(kullanici);
        await veriBaglami.SaveChangesAsync();
        return kullanici;
    }

    private static EvcilHayvanFormModeli GecerliHayvan() => new() { Ad = "Pamuk", Tur = "Kedi", Irk = "Tekir", Agirlik = 4.2m };

    private static AsiKaydiFormModeli GecerliAsiKaydi(int evcilHayvanId) =>
        new() { EvcilHayvanId = evcilHayvanId, AsiAdi = "Karma", UygulamaTarihi = new DateOnly(2025, 1, 10), SonrakiDozTarihi = new DateOnly(2025, 2, 10) };

    [Fact]
    public async Task Uye_hayvan_crud_oturum_sahibini_kullanir_ve_dogrular()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var diger = await KullaniciEkleAsync("other");
        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id));
        Assert.Null(await evcilHayvanServisi.KaydetAsync(GecerliHayvan()));
        Assert.Null(await evcilHayvanServisi.KaydetAsync(new EvcilHayvanFormModeli { Ad = "Karabaş", Tur = "Köpek" }));
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.FirstAsync(evcilHayvan => evcilHayvan.Ad == "Pamuk");
        Assert.Equal(sahip.Id, evcilHayvan.SahipId);
        Assert.Equal(2, (await evcilHayvanServisi.HayvanlarimiGetirAsync()).Count);

        var hatali = GecerliHayvan();
        hatali.Agirlik = 0;
        Assert.NotNull(await evcilHayvanServisi.KaydetAsync(hatali));
        hatali = GecerliHayvan();
        hatali.DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        Assert.NotNull(await evcilHayvanServisi.KaydetAsync(hatali));
        Assert.Equal(2, await veriBaglami.EvcilHayvanlar.CountAsync());

        var duzenleme = (await evcilHayvanServisi.FormGetirAsync(evcilHayvan.Id))!;
        duzenleme.Agirlik = 5m;
        Assert.Null(await evcilHayvanServisi.KaydetAsync(duzenleme));
        Assert.Equal(5m, (await veriBaglami.EvcilHayvanlar.AsNoTracking().FirstAsync(kayit => kayit.Id == evcilHayvan.Id)).Agirlik);
        Assert.Empty(await new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, diger.Id)).HayvanlarimiGetirAsync());

        Assert.Null(await evcilHayvanServisi.SilAsync(evcilHayvan.Id));
        Assert.Equal(1, await veriBaglami.EvcilHayvanlar.CountAsync());
    }

    [Fact]
    public async Task Uye_sahibi_degistirmeden_tum_hayvan_alanlarini_guncelleyebilir()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id));
        Assert.Null(await evcilHayvanServisi.KaydetAsync(GecerliHayvan()));
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.AsNoTracking().SingleAsync();
        var duzenleme = (await evcilHayvanServisi.FormGetirAsync(evcilHayvan.Id))!;
        duzenleme.Ad = "  Boncuk  ";
        duzenleme.Tur = "  Köpek  ";
        duzenleme.Irk = "  Golden  ";
        duzenleme.DogumTarihi = new DateOnly(2020, 5, 12);
        duzenleme.Agirlik = 24.75m;
        Assert.Null(await evcilHayvanServisi.KaydetAsync(duzenleme));

        var saklanan = (await evcilHayvanServisi.HayvanimiGetirAsync(evcilHayvan.Id))!;
        Assert.Equal(sahip.Id, saklanan.SahipId);
        Assert.Equal("Boncuk", saklanan.Ad);
        Assert.Equal("Köpek", saklanan.Tur);
        Assert.Equal("Golden", saklanan.Irk);
        Assert.Equal(duzenleme.DogumTarihi, saklanan.DogumTarihi);
        Assert.Equal(24.75m, saklanan.Agirlik);

        duzenleme.Irk = " ";
        duzenleme.DogumTarihi = null;
        duzenleme.Agirlik = null;
        Assert.Null(await evcilHayvanServisi.KaydetAsync(duzenleme));
        saklanan = (await evcilHayvanServisi.HayvanimiGetirAsync(evcilHayvan.Id))!;
        Assert.Null(saklanan.Irk);
        Assert.Null(saklanan.DogumTarihi);
        Assert.Null(saklanan.Agirlik);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("species")]
    [InlineData("breed")]
    [InlineData("birthDate")]
    [InlineData("weight")]
    public async Task Gecersiz_hayvan_guncellemesi_kayitli_alanlari_degistirmez(string alan)
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id));
        Assert.Null(await evcilHayvanServisi.KaydetAsync(GecerliHayvan()));
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.AsNoTracking().SingleAsync();
        var duzenleme = (await evcilHayvanServisi.FormGetirAsync(evcilHayvan.Id))!;
        duzenleme.Ad = "Changed";
        switch (alan)
        {
            case "name": duzenleme.Ad = " "; break;
            case "species": duzenleme.Tur = " "; break;
            case "breed": duzenleme.Irk = new string('x', 51); break;
            case "birthDate": duzenleme.DogumTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(1)); break;
            case "weight": duzenleme.Agirlik = 1000.01m; break;
        }

        Assert.NotNull(await evcilHayvanServisi.KaydetAsync(duzenleme));
        var saklanan = (await evcilHayvanServisi.HayvanimiGetirAsync(evcilHayvan.Id))!;
        Assert.Equal(evcilHayvan.Ad, saklanan.Ad);
        Assert.Equal(evcilHayvan.Tur, saklanan.Tur);
        Assert.Equal(evcilHayvan.Irk, saklanan.Irk);
        Assert.Equal(evcilHayvan.DogumTarihi, saklanan.DogumTarihi);
        Assert.Equal(evcilHayvan.Agirlik, saklanan.Agirlik);
        Assert.Equal(sahip.Id, saklanan.SahipId);
        Assert.Single(await evcilHayvanServisi.HayvanlarimiGetirAsync());
    }

    [Fact]
    public async Task Uye_idyi_degistirerek_baska_uyenin_hayvanini_degistiremez()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var saldirgan = await KullaniciEkleAsync("attacker");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();

        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, saldirgan.Id));
        var model = GecerliHayvan();
        model.Id = evcilHayvan.Id;
        model.Ad = "Ele geçirildi";
        Assert.Equal(EvcilHayvanServisi.BulunamadiMesaji, await evcilHayvanServisi.KaydetAsync(model));
        Assert.Equal(EvcilHayvanServisi.BulunamadiMesaji, await evcilHayvanServisi.SilAsync(evcilHayvan.Id));
        Assert.Null(await evcilHayvanServisi.HayvanimiGetirAsync(evcilHayvan.Id));
        Assert.Null(await evcilHayvanServisi.FormGetirAsync(evcilHayvan.Id));
        var saklanan = await veriBaglami.EvcilHayvanlar.AsNoTracking().SingleAsync();
        Assert.Equal("Pamuk", saklanan.Ad);
        Assert.Equal(sahip.Id, saklanan.SahipId);

        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, saldirgan.Id)).KaydetAsync(GecerliHayvan()));
        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await new EvcilHayvanServisi(veriBaglami, YetkiOlustur(null)).KaydetAsync(GecerliHayvan()));
    }

    [Fact]
    public async Task Randevusu_olan_hayvan_silinemez()
    {
        var veteriner = await TakvimEkleAsync();
        var randevu = await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, DateTime.Today.AddDays(-3).AddHours(10));
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.AsNoTracking().SingleAsync(evcilHayvan => evcilHayvan.Id == randevu.EvcilHayvanId);
        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, evcilHayvan.SahipId));
        Assert.NotNull(await evcilHayvanServisi.SilAsync(evcilHayvan.Id));
        Assert.Single(veriBaglami.EvcilHayvanlar);
    }

    [Fact]
    public async Task Asi_kaydi_sahibi_tarafindan_okunur_ama_uye_tarafindan_yazilamaz()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var diger = await KullaniciEkleAsync("other");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin-id"));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(evcilHayvan.Id)));
        var asiKaydi = await veriBaglami.AsiKayitlari.SingleAsync();

        var uye = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id));
        Assert.Single((await uye.TakvimiGetirAsync(evcilHayvan.Id))!.Gecmis);
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await uye.KaydetAsync(GecerliAsiKaydi(evcilHayvan.Id)));
        var duzenleme = GecerliAsiKaydi(evcilHayvan.Id);
        duzenleme.Id = asiKaydi.Id;
        duzenleme.AsiAdi = "Değişti";
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await uye.KaydetAsync(duzenleme));
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await uye.SilAsync(asiKaydi.Id));
        Assert.Null(await uye.FormGetirAsync(asiKaydi.Id));

        Assert.Null(await new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, diger.Id)).TakvimiGetirAsync(evcilHayvan.Id));
        Assert.Null(await new AsiServisi(veriBaglami, YetkiOlustur(null)).TakvimiGetirAsync(evcilHayvan.Id));
        Assert.Equal("Karma", (await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync()).AsiAdi);
        Assert.Equal(1, await veriBaglami.AsiKayitlari.CountAsync());
    }

    [Fact]
    public async Task Yalnizca_tedavi_eden_veteriner_veya_yonetici_yazar_ve_hayvan_idsi_degistirilemez()
    {
        var veteriner = await TakvimEkleAsync();
        var randevu = await RandevuEkleAsync(veteriner, RandevuDurumu.Onaylandi, DateTime.Today.AddDays(2).AddHours(10));
        var yabanciVeteriner = await KullaniciEkleAsync("stranger");
        var digerHayvan = new EvcilHayvan { Ad = "Başka", Tur = "Köpek", SahipId = veteriner.KullaniciId };
        veriBaglami.EvcilHayvanlar.Add(digerHayvan);
        await veriBaglami.SaveChangesAsync();

        var yabanci = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, yabanciVeteriner.Id));
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await yabanci.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)));

        var tedaviEden = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, veteriner.KullaniciId));
        Assert.Null(await tedaviEden.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)));
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await tedaviEden.KaydetAsync(GecerliAsiKaydi(digerHayvan.Id)));
        var asiKaydi = await veriBaglami.AsiKayitlari.SingleAsync();

        // Aynı hekim PetId'yi yetkisiz hayvana çevirirse reddedilir; kayıt taşınmaz.
        var tasinan = GecerliAsiKaydi(digerHayvan.Id);
        tasinan.Id = asiKaydi.Id;
        Assert.NotNull(await tedaviEden.KaydetAsync(tasinan));
        // Admin her iki hayvanda yazabilir ama mevcut kaydı başka hayvana taşıyamaz.
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin-id"));
        Assert.NotNull(await yonetici.KaydetAsync(tasinan));
        Assert.Equal(randevu.EvcilHayvanId, (await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync()).EvcilHayvanId);

        // Var olmayan hayvan ve kayıt Id'leri.
        Assert.NotNull(await yonetici.KaydetAsync(GecerliAsiKaydi(9999)));
        var hayalet = GecerliAsiKaydi(randevu.EvcilHayvanId);
        hayalet.Id = 9999;
        Assert.Equal(AsiServisi.BulunamadiMesaji, await yonetici.KaydetAsync(hayalet));
        Assert.Equal(AsiServisi.BulunamadiMesaji, await yonetici.SilAsync(9999));

        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await yabanci.SilAsync(asiKaydi.Id));
        Assert.Null(await tedaviEden.SilAsync(asiKaydi.Id));
        Assert.Empty(veriBaglami.AsiKayitlari);
    }

    [Fact]
    public async Task Asi_dogrulamasi_ve_gecmis_yaklasan_ayrimi()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin-id"));

        var hatali = GecerliAsiKaydi(evcilHayvan.Id);
        hatali.SonrakiDozTarihi = hatali.UygulamaTarihi;
        Assert.NotNull(await yonetici.KaydetAsync(hatali));
        hatali = GecerliAsiKaydi(evcilHayvan.Id);
        hatali.AsiAdi = "  ";
        Assert.NotNull(await yonetici.KaydetAsync(hatali));
        hatali = GecerliAsiKaydi(evcilHayvan.Id);
        hatali.UygulamaTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(1));
        hatali.SonrakiDozTarihi = null;
        Assert.NotNull(await yonetici.KaydetAsync(hatali));
        Assert.Empty(veriBaglami.AsiKayitlari);

        var bugun = DateOnly.FromDateTime(DateTime.Today);
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(evcilHayvan.Id)));
        Assert.Null(await yonetici.KaydetAsync(new() { EvcilHayvanId = evcilHayvan.Id, AsiAdi = "Kuduz", UygulamaTarihi = bugun.AddDays(-10), SonrakiDozTarihi = bugun.AddDays(20) }));
        var takvim = (await new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id)).TakvimiGetirAsync(evcilHayvan.Id))!;
        Assert.Equal(2, takvim.Gecmis.Count);
        Assert.Equal("Kuduz", takvim.Yaklasanlar.Single().AsiAdi);
    }

    [Fact]
    public async Task Uye_hayvanini_silerek_asi_kayitlarini_silemez()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvanlar = new EvcilHayvanServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, sahip.Id));
        Assert.Null(await evcilHayvanlar.KaydetAsync(GecerliHayvan()));
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.SingleAsync();
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin"));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(evcilHayvan.Id)));
        Assert.NotNull(await evcilHayvanlar.SilAsync(evcilHayvan.Id));
        Assert.Single(await veriBaglami.EvcilHayvanlar.AsNoTracking().ToListAsync());
        var asiKaydi = await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync();
        Assert.Equal("Karma", asiKaydi.AsiAdi);
        // Yetkili kişi aşıyı kaldırdıktan sonra boş hayvan kaydı silinebilir.
        Assert.Null(await yonetici.SilAsync(asiKaydi.Id));
        Assert.Null(await evcilHayvanlar.SilAsync(evcilHayvan.Id));
        Assert.Empty(veriBaglami.EvcilHayvanlar);
    }

    [Fact]
    public async Task Personel_hasta_kapsami_ve_degistirilen_asi_idsi_uygulanir()
    {
        var veteriner = await TakvimEkleAsync();
        var randevu = await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, DateTime.Today.AddDays(-3).AddHours(10));
        var digerHayvan = new EvcilHayvan { Ad = "Başka", Tur = "Köpek", SahipId = veteriner.KullaniciId };
        veriBaglami.EvcilHayvanlar.Add(digerHayvan);
        await veriBaglami.SaveChangesAsync();
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin"));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(digerHayvan.Id)));
        var kendiKayit = await veriBaglami.AsiKayitlari.SingleAsync(asiKaydi => asiKaydi.EvcilHayvanId == randevu.EvcilHayvanId);
        var digerKayit = await veriBaglami.AsiKayitlari.SingleAsync(asiKaydi => asiKaydi.EvcilHayvanId == digerHayvan.Id);
        var tedaviEden = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, veteriner.KullaniciId));
        Assert.Equal(randevu.EvcilHayvanId, (await tedaviEden.HastalariGetirAsync()).Single().Id);
        Assert.Null(await tedaviEden.HastayiGetirAsync(digerHayvan.Id));
        Assert.Null(await tedaviEden.TakvimiGetirAsync(digerHayvan.Id));
        Assert.Null(await tedaviEden.FormGetirAsync(digerKayit.Id));
        var duzenlenen = (await tedaviEden.FormGetirAsync(kendiKayit.Id))!;
        duzenlenen.Id = digerKayit.Id; // İzinli PetId korunup yalnız aşı Id'si değiştirilir.
        duzenlenen.AsiAdi = "Saldırı";
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await tedaviEden.KaydetAsync(duzenlenen));
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await tedaviEden.SilAsync(digerKayit.Id));
        var saklanan = await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync(asiKaydi => asiKaydi.Id == digerKayit.Id);
        Assert.Equal("Karma", saklanan.AsiAdi);
        Assert.Equal(digerHayvan.Id, saklanan.EvcilHayvanId);
        Assert.Equal(2, (await yonetici.HastalariGetirAsync()).Count);
        Assert.Null(await yonetici.TakvimiGetirAsync(int.MaxValue));
        Assert.Empty(await new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Uye, veteriner.KullaniciId)).HastalariGetirAsync());
        Assert.Empty(await new AsiServisi(veriBaglami, YetkiOlustur(null)).HastalariGetirAsync());
    }

    [Theory]
    [InlineData(RandevuDurumu.Beklemede, false)]
    [InlineData(RandevuDurumu.Reddedildi, false)]
    [InlineData(RandevuDurumu.IptalEdildi, false)]
    [InlineData(RandevuDurumu.Onaylandi, true)]
    [InlineData(RandevuDurumu.Tamamlandi, true)]
    public async Task Yalnizca_onayli_veya_tamamlanan_randevu_veterinere_asi_erisimi_verir(RandevuDurumu durum, bool izinli)
    {
        var veteriner = await TakvimEkleAsync();
        var randevu = await RandevuEkleAsync(veteriner, durum, DateTime.Today.AddDays(2).AddHours(10));
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin"));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)));
        var kayit = await veriBaglami.AsiKayitlari.SingleAsync();
        var asiServisi = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, veteriner.KullaniciId));

        Assert.Equal(izinli, await asiServisi.HastayiGetirAsync(randevu.EvcilHayvanId) is not null);
        Assert.Equal(izinli, await asiServisi.TakvimiGetirAsync(randevu.EvcilHayvanId) is not null);
        Assert.Equal(izinli, await asiServisi.AraAsync(randevu.EvcilHayvanId, null, null, null, false) is not null);
        Assert.Equal(izinli, await asiServisi.FormGetirAsync(kayit.Id) is not null);
        Assert.Equal(izinli, await asiServisi.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)) is null);
        Assert.Equal(izinli, await asiServisi.SilAsync(kayit.Id) is null);
    }

    [Fact]
    public async Task Tedavi_eden_veteriner_tum_asi_alanlarini_guncelleyebilir()
    {
        var veteriner = await TakvimEkleAsync();
        var randevu = await RandevuEkleAsync(veteriner, RandevuDurumu.Tamamlandi, DateTime.Today.AddDays(-3).AddHours(10));
        var asiServisi = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Veteriner, veteriner.KullaniciId));
        Assert.Null(await asiServisi.KaydetAsync(GecerliAsiKaydi(randevu.EvcilHayvanId)));
        var kayit = await veriBaglami.AsiKayitlari.SingleAsync();
        var duzenleme = (await asiServisi.FormGetirAsync(kayit.Id))!;
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        duzenleme.AsiAdi = "  Kuduz  ";
        duzenleme.UygulamaTarihi = bugun.AddDays(-1);
        duzenleme.SonrakiDozTarihi = bugun;
        Assert.Null(await asiServisi.KaydetAsync(duzenleme));
        var saklanan = await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync();
        Assert.Equal("Kuduz", saklanan.AsiAdi);
        Assert.Equal(bugun.AddDays(-1), saklanan.UygulamaTarihi);
        Assert.Equal(bugun, saklanan.SonrakiDozTarihi);
        var takvim = (await asiServisi.TakvimiGetirAsync(randevu.EvcilHayvanId))!;
        Assert.Single(takvim.Gecmis);
        Assert.Single(takvim.Yaklasanlar); // Bugünkü dozlar da yaklaşan listesinde.
        duzenleme.SonrakiDozTarihi = null;
        Assert.Null(await asiServisi.KaydetAsync(duzenleme));
        Assert.Empty((await asiServisi.TakvimiGetirAsync(randevu.EvcilHayvanId))!.Yaklasanlar);
    }

    [Fact]
    public async Task Asi_eksik_ve_varsayilan_uygulama_tarihini_reddeder()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        var asiServisi = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin"));
        var model = GecerliAsiKaydi(evcilHayvan.Id);
        model.UygulamaTarihi = null;
        Assert.NotNull(await asiServisi.KaydetAsync(model));
        model.UygulamaTarihi = default(DateOnly);
        Assert.NotNull(await asiServisi.KaydetAsync(model));
        Assert.Empty(veriBaglami.AsiKayitlari);
    }

    [Fact]
    public async Task Mvc_degistirilen_hayvan_ve_asi_idleri_bulunamadi_dondurur()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var saldirgan = await KullaniciEkleAsync("attacker");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        var yonetici = new AsiServisi(veriBaglami, KullaniciIcinYetkiOlustur(Roller.Yonetici, "admin"));
        Assert.Null(await yonetici.KaydetAsync(GecerliAsiKaydi(evcilHayvan.Id)));
        var kayit = await veriBaglami.AsiKayitlari.SingleAsync();
        var uyeYetkisi = KullaniciIcinYetkiOlustur(Roller.Uye, saldirgan.Id);
        var uye = new HasreVet.Controllers.UyeController(
            new EvcilHayvanServisi(veriBaglami, uyeYetkisi), new AsiServisi(veriBaglami, uyeYetkisi),
            new RandevuServisi(veriBaglami, uyeYetkisi));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await uye.Detay(evcilHayvan.Id));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await uye.Duzenle(evcilHayvan.Id));

        var personelYetkisi = KullaniciIcinYetkiOlustur(Roller.Veteriner, saldirgan.Id);
        var personel = new HasreVet.Controllers.AsilarController(
            new AsiServisi(veriBaglami, personelYetkisi), new RandevuServisi(veriBaglami, personelYetkisi));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await personel.Detay(evcilHayvan.Id));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await personel.Ekle(evcilHayvan.Id));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await personel.Duzenle(kayit.Id));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await personel.Kaydet(GecerliAsiKaydi(evcilHayvan.Id)));
        Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundResult>(await personel.Sil(kayit.Id));
        Assert.Equal("Karma", (await veriBaglami.AsiKayitlari.AsNoTracking().SingleAsync()).AsiAdi);
    }

    [Fact]
    public async Task Kimliksiz_rol_ve_sahip_talepleri_yazmayi_yetkilendirmez()
    {
        var sahip = await KullaniciEkleAsync("owner");
        var kimlikBilgisi = new ClaimsIdentity([
            new Claim(ClaimTypes.Role, Roller.Uye), new Claim(ClaimTypes.Role, Roller.Yonetici),
            new Claim(ClaimTypes.NameIdentifier, sahip.Id)]);
        var yetki = new YetkiBilgisi(new TestHttpBaglamErisimcisi
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) }
        });
        var evcilHayvanlar = new EvcilHayvanServisi(veriBaglami, yetki);
        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await evcilHayvanlar.KaydetAsync(GecerliHayvan()));
        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await evcilHayvanlar.SilAsync(1));
        var asiKayitlari = new AsiServisi(veriBaglami, yetki);
        Assert.Equal(AsiServisi.YazmaYetkisiMesaji, await asiKayitlari.KaydetAsync(GecerliAsiKaydi(1)));
        Assert.Empty(await asiKayitlari.HastalariGetirAsync());
        Assert.Empty(veriBaglami.EvcilHayvanlar);
        Assert.Empty(veriBaglami.AsiKayitlari);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Roller.Yonetici)]
    [InlineData(Roller.Veteriner)]
    public async Task Uye_olmayan_uye_hayvanlarini_okuyamaz_yazamaz(string? rol)
    {
        var sahip = await KullaniciEkleAsync("owner");
        var evcilHayvan = new EvcilHayvan { Ad = "Pamuk", Tur = "Kedi", SahipId = sahip.Id };
        veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        var evcilHayvanServisi = new EvcilHayvanServisi(veriBaglami, rol is null ? YetkiOlustur(null) : KullaniciIcinYetkiOlustur(rol, sahip.Id));
        Assert.Empty(await evcilHayvanServisi.HayvanlarimiGetirAsync());
        Assert.Null(await evcilHayvanServisi.HayvanimiGetirAsync(evcilHayvan.Id));
        Assert.Null(await evcilHayvanServisi.FormGetirAsync(evcilHayvan.Id));
        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await evcilHayvanServisi.KaydetAsync(GecerliHayvan()));
        Assert.Equal(EvcilHayvanServisi.UyeGerekliMesaji, await evcilHayvanServisi.SilAsync(evcilHayvan.Id));
        Assert.Single(veriBaglami.EvcilHayvanlar);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Roller.Uye)]
    [InlineData(Roller.Veteriner)]
    public async Task Tum_yonetici_yazma_servisleri_yonetici_gerektirir(string? rol)
    {
        var yetki = YetkiOlustur(rol);
        var katalog = new HizmetKatalogServisi(veriBaglami, yetki);
        var uzmanliklar = new UzmanlikServisi(veriBaglami, yetki);
        var veterinerler = new VeterinerYonetimServisi(veriBaglami, null!, new FotografDeposu(null!), yetki);
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await katalog.KaydetAsync(GecerliHizmet()));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await katalog.SilAsync(1));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await uzmanliklar.KaydetAsync(new() { Ad = "Test" }));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await uzmanliklar.SilAsync(1));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await veterinerler.KaydetAsync(new()));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await veterinerler.SilAsync(1));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await veterinerler.MusaitlikKaydetAsync(new()));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await veterinerler.MusaitlikSilAsync(1, 1));
        Assert.Equal(YetkiBilgisi.YetkiMesaji, await new KlinikServisi(veriBaglami, yetki).AyarlariKaydetAsync(new()));
    }
}
