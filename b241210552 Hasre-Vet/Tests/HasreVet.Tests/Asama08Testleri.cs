using System.Security.Claims;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HasreVet.Tests;

// Aşama 08: veteriner takvimi, muayene notu sahipliği ve üye geçmişi. Geçici SQLite kullanılır.
public sealed class Asama08Testleri : IDisposable
{
    private readonly string veritabaniDosyasi = Path.Combine(AppContext.BaseDirectory, $"hasrevet-s08-{Guid.NewGuid():N}.db");
    private readonly ApplicationDbContext veriBaglami;
    private int evcilHayvanId, completedId, pendingId;

    public Asama08Testleri()
    {
        veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False").Options);
        veriBaglami.Database.Migrate();
        VeriEkle();
    }

    public void Dispose()
    {
        veriBaglami.Dispose();
        File.Delete(veritabaniDosyasi);
    }

    private static YetkiBilgisi YetkiOlustur(string? rol, string? kullaniciId = null)
    {
        var talepler = new List<Claim>();
        if (rol is not null)
            talepler.AddRange(rol.Split(',').Select(r => new Claim(ClaimTypes.Role, r)));
        if (kullaniciId is not null) talepler.Add(new Claim(ClaimTypes.NameIdentifier, kullaniciId));
        var kimlikBilgisi = rol is null ? new ClaimsIdentity() : new ClaimsIdentity(talepler, "test");
        return new YetkiBilgisi(new TestHttpBaglamErisimcisi
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) }
        });
    }

    private RandevuServisi KullaniciOlarak(string? rol, string? kullaniciId = null) => new(veriBaglami, YetkiOlustur(rol, kullaniciId));

    private void VeriEkle()
    {
        foreach (var id in new[] { "vet1", "vet2", "m1", "m2" })
            veriBaglami.Users.Add(new ApplicationUser { Id = id, UserName = id, Ad = id, Soyad = "Test" });
        var hizmet = new KlinikHizmeti { Ad = "Muayene", SureDakika = 30, Ucret = 250m };
        var veteriner1 = new Veteriner { KullaniciId = "vet1" };
        var veteriner2 = new Veteriner { KullaniciId = "vet2" };
        var evcilHayvan = new EvcilHayvan { SahipId = "m1", Ad = "Pamuk", Tur = "Kedi" };
        veriBaglami.AddRange(hizmet, veteriner1, veteriner2, evcilHayvan);
        veriBaglami.SaveChanges();
        evcilHayvanId = evcilHayvan.Id;

        var gecmis = DateTime.Now.AddDays(-3);
        var gelecek = DateTime.Now.AddDays(3);
        var tamamlanan = new Randevu
        {
            EvcilHayvanId = evcilHayvan.Id, VeterinerId = veteriner1.Id, KlinikHizmetiId = hizmet.Id, Durum = RandevuDurumu.Tamamlandi,
            BaslangicZamani = gecmis, BitisZamani = gecmis.AddMinutes(30), SureDakika = 30, Ucret = 250m
        };
        var bekleyen = new Randevu
        {
            EvcilHayvanId = evcilHayvan.Id, VeterinerId = veteriner1.Id, KlinikHizmetiId = hizmet.Id, Durum = RandevuDurumu.Beklemede,
            BaslangicZamani = gelecek, BitisZamani = gelecek.AddMinutes(30), SureDakika = 30, Ucret = 250m
        };
        veriBaglami.Randevular.AddRange(tamamlanan, bekleyen);
        veriBaglami.SaveChanges();
        completedId = tamamlanan.Id;
        pendingId = bekleyen.Id;
    }

    private MuayeneNotuFormModeli NotMetni(int id, string metin = "Genel durum iyi.") => new() { RandevuId = id, NotMetni = metin };

    [Fact]
    public async Task Hasta_ayrintilari_yalnizca_mevcut_veterinerin_tamamlanan_ziyaretlerini_icerir()
    {
        await KullaniciOlarak(Roller.Veteriner, "vet1").NotKaydetAsync(NotMetni(completedId));
        var digerZiyaret = new Randevu
        {
            EvcilHayvanId = evcilHayvanId,
            VeterinerId = (await veriBaglami.Veterinerler.SingleAsync(veteriner => veteriner.KullaniciId == "vet2")).Id,
            KlinikHizmetiId = (await veriBaglami.KlinikHizmetleri.SingleAsync()).Id,
            BaslangicZamani = DateTime.Today.AddDays(-2).AddHours(10),
            BitisZamani = DateTime.Today.AddDays(-2).AddHours(11),
            SureDakika = 60,
            Durum = RandevuDurumu.Tamamlandi
        };
        veriBaglami.Randevular.Add(digerZiyaret);
        await veriBaglami.SaveChangesAsync();
        var yetki = YetkiOlustur(Roller.Veteriner, "vet1");
        var denetleyici = new HasreVet.Controllers.AsilarController(
            new AsiServisi(veriBaglami, yetki), new RandevuServisi(veriBaglami, yetki));
        var gorunum = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await denetleyici.Detay(evcilHayvanId));
        var model = Assert.IsType<EvcilHayvanDetayGorunumModeli>(gorunum.Model);
        Assert.Equal(completedId, Assert.Single(model.Gecmis).Id);
        Assert.Single(model.Gecmis[0].MuayeneNotlari);
        Assert.Equal(2, (await KullaniciOlarak(Roller.Uye, "m1").HayvanGecmisiniGetirAsync(evcilHayvanId)).Count);
    }

    [Fact]
    public async Task Takvim_dislayici_bitis_kullanir_ve_gecmis_tarihlere_izin_verir()
    {
        var veteriner = KullaniciOlarak(Roller.Veteriner, "vet1");
        var tamamlanan = await veriBaglami.Randevular.AsNoTracking().SingleAsync(randevu => randevu.Id == completedId);
        Assert.Equal(completedId, Assert.Single(await veteriner.TakvimGetirAsync(
            tamamlanan.BaslangicZamani, tamamlanan.BitisZamani)).Id);
        Assert.Empty(await veteriner.TakvimGetirAsync(tamamlanan.BaslangicZamani.AddDays(-1), tamamlanan.BaslangicZamani));
        Assert.Empty(await veteriner.TakvimGetirAsync(tamamlanan.BitisZamani, tamamlanan.BaslangicZamani));
        Assert.Empty(await KullaniciOlarak(Roller.Veteriner).TakvimGetirAsync(tamamlanan.BaslangicZamani, tamamlanan.BitisZamani));
    }

    [Fact]
    public async Task Veteriner_ayni_zamanda_yonetici_olsa_bile_takvim_kendisinindir()
    {
        var diger = new Randevu
        {
            EvcilHayvanId = evcilHayvanId,
            VeterinerId = (await veriBaglami.Veterinerler.SingleAsync(veteriner => veteriner.KullaniciId == "vet2")).Id,
            KlinikHizmetiId = (await veriBaglami.KlinikHizmetleri.SingleAsync()).Id,
            BaslangicZamani = DateTime.Today.AddDays(4).AddHours(10),
            BitisZamani = DateTime.Today.AddDays(4).AddHours(11),
            SureDakika = 60,
            Durum = RandevuDurumu.Beklemede
        };
        veriBaglami.Randevular.Add(diger);
        await veriBaglami.SaveChangesAsync();
        var takvim = await KullaniciOlarak(Roller.Yonetici + "," + Roller.Veteriner, "vet1")
            .TakvimGetirAsync(DateTime.Today, DateTime.Today.AddDays(14));
        Assert.Equal(pendingId, Assert.Single(takvim).Id);
    }

    [Fact]
    public async Task Takvim_controlleri_gecersiz_veya_tasan_tarihleri_reddeder()
    {
        var denetleyici = new HasreVet.Controllers.VeterinerController(KullaniciOlarak(Roller.Veteriner, "vet1"));
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await denetleyici.Listele(DateOnly.MaxValue));
        denetleyici.ModelState.AddModelError("date", "Geçersiz tarih");
        Assert.IsType<Microsoft.AspNetCore.Mvc.BadRequestObjectResult>(await denetleyici.Listele());
    }

    [Fact]
    public async Task Takvim_controlleri_gecmis_ziyaretleri_tamamlama_ve_not_icin_gosterir()
    {
        var denetleyici = new HasreVet.Controllers.VeterinerController(KullaniciOlarak(Roller.Veteriner, "vet1"));
        var tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(-4));
        var gorunum = Assert.IsType<Microsoft.AspNetCore.Mvc.ViewResult>(await denetleyici.Listele(tarih));
        var model = Assert.IsType<VeterinerTakvimiGorunumModeli>(gorunum.Model);
        Assert.Equal(tarih, model.Tarih);
        Assert.Contains(model.Randevular, randevu => randevu.Id == completedId);
    }

    [Fact]
    public async Task Kendi_veterineri_tek_not_ekleyip_duzenleyebilir()
    {
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").NotKaydetAsync(NotMetni(completedId)));
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").NotKaydetAsync(NotMetni(completedId, "Kontrol önerildi.")));
        var notlar = await veriBaglami.MuayeneNotlari.AsNoTracking().Where(muayeneNotu => muayeneNotu.RandevuId == completedId).ToListAsync();
        Assert.Single(notlar);
        Assert.Equal("Kontrol önerildi.", notlar[0].NotMetni);
    }

    [Fact]
    public async Task Diger_roller_ve_veterinerler_not_yazamaz()
    {
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet2").NotKaydetAsync(NotMetni(completedId)));
        Assert.NotNull(await KullaniciOlarak(Roller.Uye, "m1").NotKaydetAsync(NotMetni(completedId)));
        Assert.NotNull(await KullaniciOlarak(Roller.Yonetici, "admin").NotKaydetAsync(NotMetni(completedId)));
        Assert.NotNull(await KullaniciOlarak(null).NotKaydetAsync(NotMetni(completedId)));
        Assert.Empty(veriBaglami.MuayeneNotlari);
    }

    [Theory]
    [InlineData("Genel durum iyi.\nKontrol onerildi.", true)]
    [InlineData("\r\nMuayene\r\n", true)]
    [InlineData(" \t\r\n ", false)]
    public async Task Not_dogrulamasi_cok_satiri_kabul_eder_bosluklari_reddeder(string metin, bool izinli)
    {
        var hata = await KullaniciOlarak(Roller.Veteriner, "vet1").NotKaydetAsync(NotMetni(completedId, metin));
        if (izinli)
        {
            Assert.Null(hata);
            Assert.Equal(metin.Trim(), (await veriBaglami.MuayeneNotlari.AsNoTracking().SingleAsync()).NotMetni);
        }
        else
        {
            Assert.NotNull(hata);
            Assert.Empty(veriBaglami.MuayeneNotlari);
        }
    }

    [Fact]
    public async Task Not_tamamlanmis_randevu_ve_gecerli_metin_gerektirir()
    {
        var veteriner = KullaniciOlarak(Roller.Veteriner, "vet1");
        Assert.NotNull(await veteriner.NotKaydetAsync(NotMetni(pendingId)));
        Assert.NotNull(await veteriner.NotKaydetAsync(NotMetni(completedId, "   ")));
        Assert.NotNull(await veteriner.NotKaydetAsync(NotMetni(completedId, new string('a', 4001))));
        Assert.Equal(RandevuServisi.BulunamadiMesaji, await veteriner.NotKaydetAsync(NotMetni(99999)));
        Assert.Empty(veriBaglami.MuayeneNotlari);
    }

    [Fact]
    public async Task Takvim_yalnizca_kendi_randevularini_gosterir()
    {
        var baslangic = DateTime.Today;
        var bitis = DateTime.Today.AddDays(14);
        var kendi = await KullaniciOlarak(Roller.Veteriner, "vet1").TakvimGetirAsync(baslangic, bitis);
        Assert.Equal(pendingId, Assert.Single(kendi).Id);
        Assert.Empty(await KullaniciOlarak(Roller.Veteriner, "vet2").TakvimGetirAsync(baslangic, bitis));
        Assert.Empty(await KullaniciOlarak(Roller.Uye, "m1").TakvimGetirAsync(baslangic, bitis));
    }

    [Fact]
    public async Task Uye_gecmisi_kendi_hayvani_ve_tamamlanan_ziyaretlerle_sinirlidir()
    {
        await KullaniciOlarak(Roller.Veteriner, "vet1").NotKaydetAsync(NotMetni(completedId));
        var gecmis = await KullaniciOlarak(Roller.Uye, "m1").HayvanGecmisiniGetirAsync(evcilHayvanId);
        var ziyaret = Assert.Single(gecmis);
        Assert.Equal(completedId, ziyaret.Id);
        Assert.Single(ziyaret.MuayeneNotlari);
        Assert.Empty(await KullaniciOlarak(Roller.Uye, "m2").HayvanGecmisiniGetirAsync(evcilHayvanId));
        Assert.Empty(await KullaniciOlarak(Roller.Veteriner, "vet2").HayvanGecmisiniGetirAsync(evcilHayvanId));
        Assert.Empty(await KullaniciOlarak(null).HayvanGecmisiniGetirAsync(evcilHayvanId));
    }

    [Fact]
    public async Task Not_formu_yalnizca_kendi_veterinerine_aciktir()
    {
        Assert.NotNull(await KullaniciOlarak(Roller.Veteriner, "vet1").NotFormunuGetirAsync(completedId));
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet2").NotFormunuGetirAsync(completedId));
        Assert.Null(await KullaniciOlarak(Roller.Uye, "m1").NotFormunuGetirAsync(completedId));
        Assert.Null(await KullaniciOlarak(Roller.Veteriner, "vet1").NotFormunuGetirAsync(pendingId));
    }
}
