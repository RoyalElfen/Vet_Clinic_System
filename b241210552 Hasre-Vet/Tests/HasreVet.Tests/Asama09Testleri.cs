using System.Security.Claims;
using HasreVet.Controllers;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace HasreVet.Tests;

// Aşama 09: REST API yetkisi, sahiplik, filtreleme, DTO, HTTP kodları ve istatistik. Geçici SQLite kullanılır.
public sealed class Asama09Testleri : IDisposable
{
    private readonly string veritabaniDosyasi = Path.Combine(AppContext.BaseDirectory, $"hasrevet-s09-{Guid.NewGuid():N}.db");
    private readonly ApplicationDbContext veriBaglami;
    private TestServer? httpSunucusu;
    private IHost? httpKonagi;
    private readonly ServiceProvider saglayici = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
    private int evcilHayvanId, digerHayvanId, hizmetId, emptyServiceId, veterinerId;

    public Asama09Testleri()
    {
        veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False").Options);
        veriBaglami.Database.Migrate();
        VeriEkle();
    }

    public void Dispose()
    {
        httpSunucusu?.Dispose();
        httpKonagi?.Dispose();
        veriBaglami.Dispose();
        saglayici.Dispose();
        File.Delete(veritabaniDosyasi);
    }

    private YetkiBilgisi YetkiOlustur(string? rol, string? kullaniciId = null)
    {
        var talepler = new List<Claim>();
        if (rol is not null) talepler.Add(new Claim(ClaimTypes.Role, rol));
        if (kullaniciId is not null) talepler.Add(new Claim(ClaimTypes.NameIdentifier, kullaniciId));
        var kimlikBilgisi = rol is null ? new ClaimsIdentity() : new ClaimsIdentity(talepler, "test");
        return new YetkiBilgisi(new TestHttpBaglamErisimcisi
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(kimlikBilgisi) }
        });
    }

    private T Api<T>(T denetleyici) where T : ControllerBase
    {
        denetleyici.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { RequestServices = saglayici } };
        return denetleyici;
    }

    private ApiRandevularController Randevular(string? rol, string? kullaniciId = null) =>
        Api(new ApiRandevularController(new RandevuServisi(veriBaglami, YetkiOlustur(rol, kullaniciId))));

    private ApiAsilarController AsiKayitlari(string? rol, string? kullaniciId = null) =>
        Api(new ApiAsilarController(new AsiServisi(veriBaglami, YetkiOlustur(rol, kullaniciId))));

    private ApiIstatistiklerController Istatistikler(string? rol, string? kullaniciId = null) =>
        Api(new ApiIstatistiklerController(new YonetimPaneliServisi(veriBaglami, YetkiOlustur(rol, kullaniciId))));

    // Program başlatılmaz: user-secrets, örnek veri ve uygulamanın DB bağlantısı okunmaz.
    // Gerçek routing, model binding, authorization ve MVC antiforgery filtreleri çalışır.
    private HttpClient Http(string? rol = null, string? kullaniciId = null)
    {
        if (httpSunucusu is null)
        {
            httpKonagi = new HostBuilder().ConfigureWebHost(webUygulamasi => webUygulamasi
                .UseTestServer()
                .ConfigureServices(hizmetler =>
                {
                    hizmetler.AddLogging();
                    hizmetler.AddDbContext<ApplicationDbContext>(secenekler => secenekler.UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False"));
                    hizmetler.AddHttpContextAccessor();
                    hizmetler.AddScoped<YetkiBilgisi>();
                    hizmetler.AddScoped<RandevuServisi>();
                    hizmetler.AddScoped<EvcilHayvanServisi>();
                    hizmetler.AddScoped<AsiServisi>();
                    hizmetler.AddScoped<YonetimPaneliServisi>();
                    hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
                    hizmetler.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, ApiTestKimlikDogrulamaIslemcisi>("test", _ => { });
                    hizmetler.AddAuthorization();
                    hizmetler.AddControllersWithViews(secenekler =>
        {
            secenekler.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
            secenekler.Conventions.Add(new AdresAdiKurali());
        })
                        .AddApplicationPart(typeof(ApiRandevularController).Assembly);
                })
                .Configure(uygulama =>
                {
                    uygulama.UseRouting();
                    uygulama.UseAuthentication();
                    uygulama.UseAuthorization();
                    uygulama.UseEndpoints(ucNoktalari =>
                    {
                        ucNoktalari.MapControllers();
                        ucNoktalari.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");
                    });
            })).Start();
            httpSunucusu = httpKonagi.GetTestServer();
        }
        var istemci = httpSunucusu.CreateClient();
        if (rol is not null) istemci.DefaultRequestHeaders.Add("Test-Role", rol);
        if (kullaniciId is not null) istemci.DefaultRequestHeaders.Add("Test-User", kullaniciId);
        return istemci;
    }

    [Fact]
    public async Task Http_hatti_anonimi_sorgular_ve_yanlis_rolleri_yasaklar()
    {
        using var anonim = Http();
        foreach (var adres in new[] { "/api/appointments/veterinarians?serviceId=1", $"/api/pets/{evcilHayvanId}/vaccinations", "/api/admin/service-stats" })
        {
            using var yanit = await anonim.GetAsync(adres);
            Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
            Assert.Null(yanit.Headers.Location);
        }
        using var uye = Http(Roller.Uye, "m1");
        Assert.Equal(HttpStatusCode.Forbidden, (await uye.GetAsync("/api/admin/service-stats")).StatusCode);
        using var veteriner = Http(Roller.Veteriner, "vet1");
        Assert.Equal(HttpStatusCode.Forbidden, (await veteriner.GetAsync($"/api/appointments/veterinarians?serviceId={hizmetId}")).StatusCode);
    }

    [Fact]
    public async Task Http_hatti_baglar_filtreler_yaniti_serilestirir_ve_diger_hayvanlari_gizler()
    {
        using var uye = Http(Roller.Uye, "m1");
        var satirlar = await uye.GetFromJsonAsync<List<AsiKaydiYaniti>>($"/api/pets/{evcilHayvanId}/vaccinations?name=kud&upcomingOnly=true");
        Assert.Equal("Kuduz", Assert.Single(satirlar!).AsiAdi);
        using var yuk = System.Text.Json.JsonDocument.Parse(await uye.GetStringAsync($"/api/pets/{evcilHayvanId}/vaccinations?name=kud"));
        Assert.Equal(new[] { "appliedDate", "id", "nextDoseDate", "petId", "vaccineName" },
            yuk.RootElement[0].EnumerateObject().Select(p => p.Name).OrderBy(n => n).ToArray());
        Assert.Empty((await uye.GetFromJsonAsync<List<AsiKaydiYaniti>>($"/api/pets/{evcilHayvanId}/vaccinations?name=missing"))!);
        Assert.Equal(HttpStatusCode.NotFound, (await uye.GetAsync($"/api/pets/{digerHayvanId}/vaccinations")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await uye.GetAsync("/api/pets/99999/vaccinations")).StatusCode);
        foreach (var sorgu in new[] { "date=invalid", "date=9999-12-31", "date=2026-01-01", "date=2030-01-01&excludeId=-1" })
        {
            using var yanit = await uye.GetAsync($"/api/appointments/times?serviceId={hizmetId}&veterinarianId={veterinerId}&petId={evcilHayvanId}&{sorgu}");
            Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
            Assert.Equal("application/problem+json", yanit.Content.Headers.ContentType!.MediaType);
        }
        Assert.Equal(HttpStatusCode.BadRequest, (await uye.GetAsync($"/api/pets/{evcilHayvanId}/vaccinations?upcomingOnly=invalid")).StatusCode);
        var veterinerler = await uye.GetFromJsonAsync<List<VeterinerSecenekYaniti>>($"/api/appointments/veterinarians?serviceId={hizmetId}");
        Assert.Equal(veterinerId, Assert.Single(veterinerler!).Id);
        var tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(2)).ToString("yyyy-MM-dd");
        var saatler = await uye.GetFromJsonAsync<MusaitSaatlerYaniti>($"/api/appointments/times?serviceId={hizmetId}&veterinarianId={veterinerId}&petId={evcilHayvanId}&date={tarih}");
        Assert.Contains("09:00", saatler!.Saatler);
        using var iliskisizVeteriner = Http(Roller.Veteriner, "vet2");
        Assert.Equal(HttpStatusCode.NotFound, (await iliskisizVeteriner.GetAsync($"/api/pets/{evcilHayvanId}/vaccinations")).StatusCode);
    }

    [Fact]
    public async Task Http_yonetici_istatistikleri_ve_mvc_antiforgery_filtrelerden_gecer()
    {
        using var yonetici = Http(Roller.Yonetici, "admin");
        var istatistik = await yonetici.GetFromJsonAsync<HizmetIstatistikYaniti>("/api/admin/service-stats");
        Assert.Equal(4, istatistik!.ToplamRandevu);
        Assert.Equal(550m, istatistik.ToplamTamamlananGelir);
        Assert.Equal(HttpStatusCode.BadRequest, (await yonetici.GetAsync("/api/admin/service-stats?from=2030-02-01&to=2030-01-01")).StatusCode);
        using var uye = Http(Roller.Uye, "m1");
        var once = await veriBaglami.Randevular.CountAsync();
        using var yanit = await uye.PostAsync("/Appointments/Save", new FormUrlEncodedContent(new Dictionary<string, string>()));
        Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        Assert.Equal(once, await veriBaglami.Randevular.CountAsync());
    }

    [Theory]
    [InlineData("/Member/Save", Roller.Uye)]
    [InlineData("/Member/Delete", Roller.Uye)]
    [InlineData("/Appointments/Save", Roller.Uye)]
    [InlineData("/Appointments/Cancel", Roller.Uye)]
    [InlineData("/Appointments/Approve", Roller.Veteriner)]
    [InlineData("/Appointments/Reject", Roller.Veteriner)]
    [InlineData("/Appointments/Complete", Roller.Veteriner)]
    [InlineData("/Appointments/SaveNote", Roller.Veteriner)]
    [InlineData("/Appointments/Delete", Roller.Yonetici)]
    [InlineData("/Vaccinations/Save", Roller.Veteriner)]
    [InlineData("/Vaccinations/Delete", Roller.Veteriner)]
    public async Task Mvc_yazmalari_eksik_ve_sahte_antiforgery_tokenlarini_reddeder(string yol, string rol)
    {
        using var istemci = Http(rol, rol == Roller.Uye ? "m1" : rol == Roller.Veteriner ? "vet1" : "admin");
        var oncekiHayvanlar = await veriBaglami.EvcilHayvanlar.AsNoTracking().OrderBy(evcilHayvan => evcilHayvan.Id).Select(evcilHayvan => evcilHayvan.Id).ToArrayAsync();
        var oncekiRandevular = await veriBaglami.Randevular.AsNoTracking().OrderBy(randevu => randevu.Id)
            .Select(randevu => new { randevu.Id, randevu.Durum }).ToArrayAsync();
        var oncekiAsilar = await veriBaglami.AsiKayitlari.AsNoTracking().OrderBy(asiKaydi => asiKaydi.Id).Select(asiKaydi => asiKaydi.Id).ToArrayAsync();
        var oncekiNotlar = await veriBaglami.MuayeneNotlari.CountAsync();
        foreach (var token in new[] { "", "forged-token" })
        {
            var form = new Dictionary<string, string>
            {
                ["id"] = oncekiRandevular.First().Id.ToString(),
                ["petId"] = evcilHayvanId.ToString(),
                ["appointmentId"] = oncekiRandevular.First().Id.ToString(),
                ["note"] = "Unauthorized change"
            };
            if (token.Length > 0) form["__RequestVerificationToken"] = token;
            using var yanit = await istemci.PostAsync(yol, new FormUrlEncodedContent(form));
            Assert.Equal(HttpStatusCode.BadRequest, yanit.StatusCode);
        }
        Assert.Equal(oncekiHayvanlar, await veriBaglami.EvcilHayvanlar.AsNoTracking().OrderBy(evcilHayvan => evcilHayvan.Id).Select(evcilHayvan => evcilHayvan.Id).ToArrayAsync());
        Assert.Equal(oncekiRandevular, await veriBaglami.Randevular.AsNoTracking().OrderBy(randevu => randevu.Id)
            .Select(randevu => new { randevu.Id, randevu.Durum }).ToArrayAsync());
        Assert.Equal(oncekiAsilar, await veriBaglami.AsiKayitlari.AsNoTracking().OrderBy(asiKaydi => asiKaydi.Id).Select(asiKaydi => asiKaydi.Id).ToArrayAsync());
        Assert.Equal(oncekiNotlar, await veriBaglami.MuayeneNotlari.CountAsync());
    }

    [Fact]
    public async Task Ortak_servisler_gecersiz_filtreleri_ve_yetkisiz_veteriner_sorgularini_reddeder()
    {
        var asiKayitlari = new AsiServisi(veriBaglami, YetkiOlustur(Roller.Yonetici, "admin"));
        Assert.Null(await asiKayitlari.AraAsync(evcilHayvanId, new string('x', 101), null, null, false));
        Assert.Null(await asiKayitlari.AraAsync(evcilHayvanId, null, DateOnly.MaxValue, DateOnly.MinValue, false));
        foreach (var rol in new[] { Roller.Veteriner, "Unknown", null })
        {
            var randevuServisi = new RandevuServisi(veriBaglami, YetkiOlustur(rol, "vet1"));
            Assert.Empty(await randevuServisi.VeterinerleriGetirAsync(hizmetId));
            Assert.NotEqual(200, (await randevuServisi.VeterinerIsteginiKontrolEtAsync(hizmetId)).Status);
        }
        Assert.Equal(400, Kod((await Randevular(Roller.Uye, "m1").Saatler(hizmetId, veterinerId, evcilHayvanId, DateOnly.MaxValue)).Result!));
    }

    private void VeriEkle()
    {
        foreach (var id in new[] { "vet1", "vet2", "m1", "m2" })
            veriBaglami.Users.Add(new ApplicationUser { Id = id, UserName = id, Ad = id, Soyad = "Test" });
        var hizmet = new KlinikHizmeti { Ad = "Muayene", SureDakika = 30, Ucret = 250m };
        var bosHizmet = new KlinikHizmeti { Ad = "Röntgen", SureDakika = 30, Ucret = 400m };
        var veteriner1 = new Veteriner { KullaniciId = "vet1" };
        var veteriner2 = new Veteriner { KullaniciId = "vet2" };
        var evcilHayvan = new EvcilHayvan { SahipId = "m1", Ad = "Pamuk", Tur = "Kedi" };
        var digerHayvan = new EvcilHayvan { SahipId = "m2", Ad = "Boncuk", Tur = "Köpek" };
        veriBaglami.AddRange(hizmet, bosHizmet, veteriner1, veteriner2, evcilHayvan, digerHayvan);
        veriBaglami.Klinikler.Add(new Klinik
        {
            Ad = "Test", Adres = "Adres", Telefon = "0264 000 00 00",
            CalismaSaatleri = Enum.GetValues<DayOfWeek>().Select(d => new KlinikCalismaSaati
            {
                Gun = d, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0)
            }).ToList()
        });
        veriBaglami.SaveChanges();
        evcilHayvanId = evcilHayvan.Id;
        digerHayvanId = digerHayvan.Id;
        hizmetId = hizmet.Id;
        emptyServiceId = bosHizmet.Id;
        veterinerId = veteriner1.Id;

        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { VeterinerId = veteriner1.Id, KlinikHizmetiId = hizmet.Id });
        veriBaglami.VeterinerMusaitlikleri.AddRange(Enum.GetValues<DayOfWeek>().Select(d => new VeterinerMusaitligi
        {
            VeterinerId = veteriner1.Id, Gun = d, BaslangicZamani = new TimeOnly(9, 0), BitisZamani = new TimeOnly(12, 0)
        }));

        var bugun = DateOnly.FromDateTime(DateTime.Today);
        veriBaglami.AsiKayitlari.AddRange(
            new AsiKaydi { EvcilHayvanId = evcilHayvan.Id, AsiAdi = "Kuduz", UygulamaTarihi = bugun.AddDays(-200), SonrakiDozTarihi = bugun.AddDays(165) },
            new AsiKaydi { EvcilHayvanId = evcilHayvan.Id, AsiAdi = "Karma", UygulamaTarihi = bugun.AddDays(-400), SonrakiDozTarihi = bugun.AddDays(-35) },
            new AsiKaydi { EvcilHayvanId = digerHayvan.Id, AsiAdi = "Kuduz", UygulamaTarihi = bugun.AddDays(-10) });

        var gecmis = DateTime.Now.AddDays(-5);
        var gelecek = DateTime.Now.AddDays(5);
        veriBaglami.Randevular.AddRange(
            Ziyaret(evcilHayvan.Id, veteriner1.Id, hizmet.Id, RandevuDurumu.Tamamlandi, gecmis, 250m),
            Ziyaret(evcilHayvan.Id, veteriner1.Id, hizmet.Id, RandevuDurumu.Tamamlandi, gecmis.AddDays(-1), 300m),
            Ziyaret(evcilHayvan.Id, veteriner1.Id, hizmet.Id, RandevuDurumu.Beklemede, gelecek, 250m),
            Ziyaret(evcilHayvan.Id, veteriner1.Id, hizmet.Id, RandevuDurumu.IptalEdildi, gelecek.AddDays(1), 250m));
        veriBaglami.SaveChanges();
    }

    private static Randevu Ziyaret(int evcilHayvan, int veteriner, int hizmet, RandevuDurumu durum, DateTime baslangic, decimal ucret) => new()
    {
        EvcilHayvanId = evcilHayvan, VeterinerId = veteriner, KlinikHizmetiId = hizmet, Durum = durum,
        BaslangicZamani = baslangic, BitisZamani = baslangic.AddMinutes(30), SureDakika = 30, Ucret = ucret
    };

    private static int Kod(ActionResult sonuc) => ((ObjectResult)sonuc).StatusCode!.Value;

    // ---------- Aşı geçmişi ----------

    [Fact]
    public async Task Asilar_sahip_kendi_hayvanini_yeniden_eskiye_siralanmis_gorur()
    {
        var sonuc = await AsiKayitlari(Roller.Uye, "m1").Getir(evcilHayvanId, null, null, null);
        var liste = Assert.IsType<List<AsiKaydiYaniti>>(sonuc.Value);
        Assert.Equal(["Kuduz", "Karma"], liste.Select(asiKaydiYaniti => asiKaydiYaniti.AsiAdi));
        Assert.All(liste, asiKaydiYaniti => Assert.Equal(evcilHayvanId, asiKaydiYaniti.EvcilHayvanId));
    }

    [Fact]
    public async Task Asilar_diger_uye_bilinmeyen_hayvan_ve_anonim_reddedilir()
    {
        Assert.Equal(404, Kod((await AsiKayitlari(Roller.Uye, "m2").Getir(evcilHayvanId, null, null, null)).Result!));
        Assert.Equal(404, Kod((await AsiKayitlari(Roller.Uye, "m1").Getir(99999, null, null, null)).Result!));
        // Servis katmanı da oturumsuz çağrıyı reddeder (null = yetkisiz).
        Assert.Null(await new AsiServisi(veriBaglami, YetkiOlustur(null)).AraAsync(evcilHayvanId, null, null, null, false));
    }

    [Fact]
    public async Task Asilar_veteriner_hayvanla_randevu_gerektirir()
    {
        Assert.IsType<List<AsiKaydiYaniti>>((await AsiKayitlari(Roller.Veteriner, "vet1").Getir(evcilHayvanId, null, null, null)).Value);
        Assert.Equal(404, Kod((await AsiKayitlari(Roller.Veteriner, "vet2").Getir(evcilHayvanId, null, null, null)).Result!));
        Assert.IsType<List<AsiKaydiYaniti>>((await AsiKayitlari(Roller.Yonetici, "admin").Getir(digerHayvanId, null, null, null)).Value);
    }

    [Fact]
    public async Task Asilar_ad_tarih_ve_yaklasana_gore_filtrelenir()
    {
        var api = AsiKayitlari(Roller.Yonetici, "admin");
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        Assert.Equal(["Kuduz"], (await api.Getir(evcilHayvanId, "kud", null, null)).Value!.Select(asiKaydiYaniti => asiKaydiYaniti.AsiAdi));
        Assert.Equal(["Kuduz"], (await api.Getir(evcilHayvanId, null, bugun.AddDays(-300), bugun, false)).Value!.Select(asiKaydiYaniti => asiKaydiYaniti.AsiAdi));
        Assert.Equal(["Karma"], (await api.Getir(evcilHayvanId, null, null, bugun.AddDays(-300))).Value!.Select(asiKaydiYaniti => asiKaydiYaniti.AsiAdi));
        Assert.Equal(["Kuduz"], (await api.Getir(evcilHayvanId, null, null, null, true)).Value!.Select(asiKaydiYaniti => asiKaydiYaniti.AsiAdi));
        Assert.Empty((await api.Getir(evcilHayvanId, "yok", null, null)).Value!);
    }

    [Fact]
    public async Task Asilar_gecersiz_girdi_400_dondurur()
    {
        var api = AsiKayitlari(Roller.Yonetici, "admin");
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        Assert.Equal(400, Kod((await api.Getir(0, null, null, null)).Result!));
        Assert.Equal(400, Kod((await api.Getir(evcilHayvanId, null, bugun, bugun.AddDays(-1))).Result!));
        Assert.Equal(400, Kod((await api.Getir(evcilHayvanId, new string('a', 101), null, null)).Result!));
    }

    // ---------- Uygun hekim ve saat ----------

    [Fact]
    public async Task Veterinerler_hizmeti_dogrular_ve_yanit_dondurur()
    {
        var api = Randevular(Roller.Uye, "m1");
        Assert.Equal(400, Kod((await api.Veterinerler(0)).Result!));
        Assert.Equal(404, Kod((await api.Veterinerler(99999)).Result!));
        var liste = Assert.IsType<List<VeterinerSecenekYaniti>>((await api.Veterinerler(hizmetId)).Value);
        Assert.Equal(veterinerId, Assert.Single(liste).Id);
        Assert.Empty((await api.Veterinerler(emptyServiceId)).Value!);
    }

    [Fact]
    public async Task Saatler_bos_saatleri_dondurur_dolu_olanlari_gizler()
    {
        var gun = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        var api = Randevular(Roller.Uye, "m1");
        var once = Assert.IsType<MusaitSaatlerYaniti>((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun)).Value);
        Assert.Contains("09:00", once.Saatler);
        Assert.DoesNotContain("11:45", once.Saatler); // 30 dk hizmet 12:00'den sonra bitemez

        veriBaglami.Randevular.Add(Ziyaret(digerHayvanId, veterinerId, hizmetId, RandevuDurumu.Onaylandi, gun.ToDateTime(new TimeOnly(9, 0)), 250m));
        await veriBaglami.SaveChangesAsync();
        var sonra = (await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun)).Value!;
        Assert.DoesNotContain("09:00", sonra.Saatler);
        Assert.DoesNotContain("09:15", sonra.Saatler);
        Assert.Contains("09:30", sonra.Saatler);
    }

    [Fact]
    public async Task Saatler_gecersiz_girdiyi_dogru_durum_kodlariyla_reddeder()
    {
        var gun = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        var api = Randevular(Roller.Uye, "m1");
        Assert.Equal(400, Kod((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, null)).Result!));
        Assert.Equal(400, Kod((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, DateOnly.FromDateTime(DateTime.Today.AddDays(-1)))).Result!));
        Assert.Equal(400, Kod((await api.Saatler(0, veterinerId, evcilHayvanId, gun)).Result!));
        Assert.Equal(400, Kod((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun, -1)).Result!));
        Assert.Equal(404, Kod((await api.Saatler(99999, veterinerId, evcilHayvanId, gun)).Result!));
        Assert.Equal(404, Kod((await api.Saatler(hizmetId, 99999, evcilHayvanId, gun)).Result!));
        Assert.Equal(400, Kod((await api.Saatler(emptyServiceId, veterinerId, evcilHayvanId, gun)).Result!)); // veteriner bu hizmeti vermiyor
    }

    [Fact]
    public async Task Saatler_hayvan_sahipligini_ve_rolleri_uygular()
    {
        var gun = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        // Üye başkasının hayvanı için saat göremez; bilgi sızmaması için 404.
        Assert.Equal(404, Kod((await Randevular(Roller.Uye, "m1").Saatler(hizmetId, veterinerId, digerHayvanId, gun)).Result!));
        // Admin her hayvan için görebilir.
        Assert.IsType<MusaitSaatlerYaniti>((await Randevular(Roller.Yonetici, "admin").Saatler(hizmetId, veterinerId, digerHayvanId, gun)).Value);
        // Veteriner randevu alamaz: servis 403 döner, saat listesi boştur.
        var randevuServisi = new RandevuServisi(veriBaglami, YetkiOlustur(Roller.Veteriner, "vet1"));
        Assert.Equal(403, (await randevuServisi.SaatIsteginiKontrolEtAsync(hizmetId, veterinerId, evcilHayvanId, 0)).Status);
        Assert.Empty(await randevuServisi.MusaitSaatleriGetirAsync(hizmetId, veterinerId, evcilHayvanId, gun));
        Assert.Equal(401, (await new RandevuServisi(veriBaglami, YetkiOlustur(null)).SaatIsteginiKontrolEtAsync(hizmetId, veterinerId, evcilHayvanId, 0)).Status);
    }

    [Fact]
    public async Task Saatler_excludeId_kendi_duzenlenebilir_randevusunu_gerektirir()
    {
        var gun = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
        var bekleyen = await veriBaglami.Randevular.FirstAsync(randevu => randevu.Durum == RandevuDurumu.Beklemede);
        var tamamlanan = await veriBaglami.Randevular.FirstAsync(randevu => randevu.Durum == RandevuDurumu.Tamamlandi);
        var api = Randevular(Roller.Uye, "m1");
        Assert.IsType<MusaitSaatlerYaniti>((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun, bekleyen.Id)).Value);
        Assert.Equal(400, Kod((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun, tamamlanan.Id)).Result!));
        Assert.Equal(404, Kod((await api.Saatler(hizmetId, veterinerId, evcilHayvanId, gun, 99999)).Result!));
        // m2 kendi hayvanıyla m1'in randevusunu düzenleme olarak veremez.
        Assert.Equal(404, Kod((await Randevular(Roller.Uye, "m2").Saatler(hizmetId, veterinerId, digerHayvanId, gun, bekleyen.Id)).Result!));
    }

    // ---------- Admin istatistikleri ----------

    [Fact]
    public async Task Istatistikler_hizmet_basina_sayar_ve_yalnizca_tamamlanan_geliri_toplar()
    {
        var yanit = Assert.IsType<HizmetIstatistikYaniti>((await Istatistikler(Roller.Yonetici, "admin").Getir(null, null)).Value);
        var muayene = yanit.Hizmetler.Single(hizmetIstatistigi => hizmetIstatistigi.HizmetId == hizmetId);
        Assert.Equal(4, muayene.RandevuSayisi);
        Assert.Equal(2, muayene.TamamlananSayisi);
        Assert.Equal(550m, muayene.TamamlananGelir);
        var rontgen = yanit.Hizmetler.Single(hizmetIstatistigi => hizmetIstatistigi.HizmetId == emptyServiceId);
        Assert.Equal(0, rontgen.RandevuSayisi);
        Assert.Equal(0m, rontgen.TamamlananGelir);
        Assert.Equal(4, yanit.ToplamRandevu);
        Assert.Equal(550m, yanit.ToplamTamamlananGelir);
    }

    [Fact]
    public async Task Istatistikler_tarih_araligi_bitis_gunu_dahil_randevulari_filtreler()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var api = Istatistikler(Roller.Yonetici, "admin");
        var son = (await api.Getir(bugun.AddDays(-5), bugun.AddDays(-5))).Value!;
        Assert.Equal(1, son.ToplamRandevu);
        Assert.Equal(250m, son.ToplamTamamlananGelir);
        Assert.Equal(0, (await api.Getir(bugun.AddDays(-100), bugun.AddDays(-50))).Value!.ToplamRandevu);
    }

    [Fact]
    public async Task Istatistikler_gecersiz_araligi_ve_yonetici_olmayani_servis_duzeyinde_reddeder()
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        Assert.Equal(400, Kod((await Istatistikler(Roller.Yonetici, "admin").Getir(bugun, bugun.AddDays(-1))).Result!));

        // Controller [Authorize] dışında servis de denetler (MVC/MCP aynı servisi kullanır).
        foreach (var rol in new[] { Roller.Uye, Roller.Veteriner, null })
        {
            var yonetimPaneliServisi = new YonetimPaneliServisi(veriBaglami, YetkiOlustur(rol, "m1"));
            Assert.Equal(YetkiBilgisi.YetkiMesaji, (await yonetimPaneliServisi.HizmetIstatistikleriniGetirAsync()).Error);
            Assert.Null(await yonetimPaneliServisi.GetirAsync());
        }
        Assert.Equal(403, Kod((await Istatistikler(Roller.Uye, "m1").Getir(null, null)).Result!));
    }

    [Fact]
    public void Api_controllerlari_dogru_rolleri_gerektirir()
    {
        Assert.Equal(Roller.Yonetici, RolleriGetir<ApiIstatistiklerController>());
        Assert.DoesNotContain(Roller.Veteriner, RolleriGetir<ApiRandevularController>());
        Assert.Contains(Roller.Uye, RolleriGetir<ApiAsilarController>());
        Assert.All(new[] { typeof(ApiIstatistiklerController), typeof(ApiRandevularController), typeof(ApiAsilarController) },
            t => Assert.NotNull(Attribute.GetCustomAttribute(t, typeof(ApiControllerAttribute))));
    }

    private static string RolleriGetir<T>() =>
        ((Microsoft.AspNetCore.Authorization.AuthorizeAttribute)Attribute.GetCustomAttribute(
            typeof(T), typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute))!).Roles!;
}
