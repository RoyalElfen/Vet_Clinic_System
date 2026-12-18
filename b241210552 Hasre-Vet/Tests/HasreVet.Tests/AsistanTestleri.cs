using System.Net;
using System.Text;
using System.Text.Json;
using HasreVet.Controllers;
using HasreVet.Data;
using HasreVet.Mcp;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.Servisler.Asistan;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace HasreVet.Tests;

// Hasre AI: gerçek MCP sunucusu ve istemcisi, geçici SQLite ve sahte Ollama ile.
public sealed class AsistanTestleri : IDisposable
{
    private readonly string veritabaniDosyasi = Path.Combine(AppContext.BaseDirectory, $"hasrevet-ai-{Guid.NewGuid():N}.db");
    private readonly ApplicationDbContext veriBaglami;
    private readonly SahteOllama ollamaSunucusu = new();
    private readonly IHost sunucuKonagi;
    private readonly TestServer sunucu;

    public AsistanTestleri()
    {
        veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False").Options);
        veriBaglami.Database.Migrate();
        VeriEkle();

        TestServer? mevcut = null;
        sunucuKonagi = new HostBuilder().ConfigureWebHost(webUygulamasi => webUygulamasi.UseTestServer()
            .ConfigureServices(hizmetler =>
            {
                hizmetler.AddLogging();
                hizmetler.AddRouting();
                hizmetler.AddDbContext<ApplicationDbContext>(o => o.UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False"));
                hizmetler.AddHttpContextAccessor();
                hizmetler.AddScoped<YetkiBilgisi>();
                hizmetler.AddScoped<RandevuServisi>();
                hizmetler.AddScoped<AsiServisi>();
                hizmetler.AddScoped<EvcilHayvanServisi>();
                hizmetler.AddScoped<KlinikServisi>();
                hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
                hizmetler.AddIdentity<ApplicationUser, IdentityRole>()
                    .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
                hizmetler.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme);
                hizmetler.AddAuthorization();
                hizmetler.AddMcpServer().WithHttpTransport(o => o.Stateless = true).WithTools<HasreVetMcpAraclari>();

                hizmetler.Configure<AsistanAyarlari>(asistanAyarlari => asistanAyarlari.McpAdresi = "http://localhost/mcp");
                hizmetler.AddSingleton(TimeProvider.System);
                hizmetler.AddSingleton<AsistanOturumlari>();
                hizmetler.AddHttpClient<OllamaIstemcisi>().ConfigurePrimaryHttpMessageHandler(() => ollamaSunucusu);
                hizmetler.AddHttpClient(McpAracIstemcisi.HttpIstemciAdi).ConfigurePrimaryHttpMessageHandler(() => mevcut!.CreateHandler());
                hizmetler.AddScoped<McpAracIstemcisi>();
                hizmetler.AddScoped<AsistanServisi>();
            })
            .Configure(uygulama =>
            {
                uygulama.UseRouting();
                uygulama.UseAuthentication();
                uygulama.UseAuthorization();
                uygulama.UseEndpoints(e => e.HasreVetMcpUcNoktasiniEsle());
            })).Start();
        sunucu = mevcut = sunucuKonagi.GetTestServer();
    }

    public void Dispose()
    {
        sunucu.Dispose();
        sunucuKonagi.Dispose();
        veriBaglami.Dispose();
        File.Delete(veritabaniDosyasi);
    }

    private void VeriEkle()
    {
        foreach (var id in new[] { "vet1", "m1", "m2" })
            veriBaglami.Users.Add(new ApplicationUser
            {
                Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), Email = $"{id}@example.test",
                Ad = id, Soyad = "Test", SecurityStamp = Guid.NewGuid().ToString()
            });
        veriBaglami.Roles.Add(new IdentityRole { Id = "member-role", Name = Roller.Uye, NormalizedName = Roller.Uye.ToUpperInvariant() });
        veriBaglami.UserRoles.AddRange(new IdentityUserRole<string> { UserId = "m1", RoleId = "member-role" },
            new IdentityUserRole<string> { UserId = "m2", RoleId = "member-role" });
        var hizmet = new KlinikHizmeti { Ad = "Genel Muayene", SureDakika = 30, Ucret = 250m };
        var veteriner = new Veteriner { KullaniciId = "vet1" };
        var evcilHayvan = new EvcilHayvan { SahipId = "m1", Ad = "Pamuk", Tur = "Kedi" };
        veriBaglami.AddRange(hizmet, veteriner, evcilHayvan, new EvcilHayvan { SahipId = "m2", Ad = "Boncuk", Tur = "Köpek" });
        veriBaglami.Klinikler.Add(new Klinik
        {
            Ad = "Test", Adres = "Adres", Telefon = "0264 000 00 00",
            CalismaSaatleri = Enum.GetValues<DayOfWeek>().Select(d => new KlinikCalismaSaati
            {
                Gun = d, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0)
            }).ToList()
        });
        veriBaglami.SaveChanges();
        veriBaglami.VeterinerHizmetleri.Add(new VeterinerHizmeti { VeterinerId = veteriner.Id, KlinikHizmetiId = hizmet.Id });
        veriBaglami.VeterinerMusaitlikleri.AddRange(Enum.GetValues<DayOfWeek>().Select(d => new VeterinerMusaitligi
        {
            VeterinerId = veteriner.Id, Gun = d, BaslangicZamani = new TimeOnly(9, 0), BitisZamani = new TimeOnly(12, 0)
        }));
        veriBaglami.AsiKayitlari.Add(new AsiKaydi
        {
            EvcilHayvanId = evcilHayvan.Id, AsiAdi = "Kuduz", UygulamaTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(-100)),
            SonrakiDozTarihi = DateOnly.FromDateTime(DateTime.Today.AddDays(265))
        });
        veriBaglami.SaveChanges();
    }

    // Her çağrı ayrı bir HTTP isteği gibi yeni bir servis kapsamında çalışır.
    private async Task<T> KullaniciOlarak<T>(string kullaniciId, Func<AsistanServisi, ApplicationUser, Task<T>> calisacakIs)
    {
        using var kapsam = sunucu.Services.CreateScope();
        var kullanici = await kapsam.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(kullaniciId);
        return await calisacakIs(kapsam.ServiceProvider.GetRequiredService<AsistanServisi>(), kullanici!);
    }

    private Task<GorunumModelleri.AsistanYaniti> Soyle(string kullaniciId, string mesaj, string? islem = null) =>
        KullaniciOlarak(kullaniciId, (asistan, kullanici) => asistan.SohbetAsync(kullanici, mesaj, islem));

    private static object RandevuDeseni(string evcilHayvan = "Pamuk", string time = "09:00") =>
        new { hayvan = evcilHayvan, hizmet = "muayene", tarih = "2020-01-01", saat = time };

    [Fact]
    public async Task Hizli_islemler_modeli_cagirmadan_mcp_araclarini_kullanir()
    {
        Assert.Contains("Pamuk (Kedi)", (await Soyle("m1", "Hayvanlarım", "pets")).Metin);
        Assert.DoesNotContain("Boncuk", (await Soyle("m1", "Hayvanlarım", "pets")).Metin);
        Assert.Contains("Genel Muayene: 30 dk, 250,00 ₺", (await Soyle("m1", "Hizmetler", "services")).Metin);
        var asilar = (await Soyle("m1", "Aşı takvimim", "vaccines")).Metin;
        Assert.Contains("Kuduz", asilar);
        Assert.Contains("Yaklaşan dozlar", asilar);
        Assert.Contains("Örnek", (await Soyle("m1", "Randevu al", "book")).Metin);
        Assert.Empty(ollamaSunucusu.Istekler);
    }

    [Fact]
    public async Task Randevu_yalnizca_sunucu_onayindan_sonra_yazilir()
    {
        ollamaSunucusu.Call("randevu_olustur", RandevuDeseni());
        var yanit = await Soyle("m1", "Pamuk için yarın saat 10:00 muayene randevusu al");
        var kart = Assert.IsType<GorunumModelleri.AsistanKarti>(yanit.Oneri);
        Assert.Equal("10:00", kart.Saat); // Kullanıcının söylediği saat, modelin verdiğinden önceliklidir.
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());

        // "evet" yazmak, başka kullanıcı veya uydurma Id onay sayılmaz.
        Assert.Equal(AsistanServisi.SuresiDolduMesaji, (await KullaniciOlarak("m2", (asistanServisi, u) => asistanServisi.OnaylaAsync(u, kart.OneriId))).Metin);
        Assert.Equal(AsistanServisi.SuresiDolduMesaji, (await KullaniciOlarak("m1", (asistanServisi, u) => asistanServisi.OnaylaAsync(u, "uydurma"))).Metin);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());

        Assert.Contains("oluşturuldu", (await KullaniciOlarak("m1", (asistanServisi, u) => asistanServisi.OnaylaAsync(u, kart.OneriId))).Metin);
        var kaydedilen = await veriBaglami.Randevular.AsNoTracking().SingleAsync();
        Assert.Equal(DateTime.Today.AddDays(1).AddHours(10), kaydedilen.BaslangicZamani); // "yarın" modelin tarihinden önceliklidir.
        Assert.Equal(RandevuDurumu.Beklemede, kaydedilen.Durum);

        Assert.Equal(AsistanServisi.SuresiDolduMesaji, (await KullaniciOlarak("m1", (asistanServisi, u) => asistanServisi.OnaylaAsync(u, kart.OneriId))).Metin);
        Assert.Equal(1, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Yeni_mesaj_ve_dolu_saat_onaylanabilir_oneri_birakmaz()
    {
        ollamaSunucusu.Call("randevu_olustur", RandevuDeseni());
        var kart = (await Soyle("m1", "Pamuk için yarın saat 09:00 muayene")).Oneri!;
        ollamaSunucusu.Metin("Peki, başka nasıl yardımcı olabilirim?");
        await Soyle("m1", "vazgeçtim");
        Assert.Equal(AsistanServisi.SuresiDolduMesaji, (await KullaniciOlarak("m1", (asistanServisi, u) => asistanServisi.OnaylaAsync(u, kart.OneriId))).Metin);

        ollamaSunucusu.Call("randevu_olustur", RandevuDeseni(time: "15:00"));
        var yanit = await Soyle("m1", "Pamuk için yarın saat 15:00 muayene");
        Assert.Null(yanit.Oneri);
        Assert.Contains("Uygun saatler: 09:00", yanit.Metin);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Temizleme_istekleri_modeli_atlar_ve_randevu_baglami_mesajlar_arasinda_korunur()
    {
        Assert.Contains("250,00 ₺", (await Soyle("m1", "muayene ücreti ne kadar?")).Metin);
        Assert.Contains("Kuduz", (await Soyle("m1", "Pamuk'un aşıları neler?")).Metin);
        Assert.Contains("09:00", (await Soyle("m1", "yarın muayene için uygun saatler neler?")).Metin);
        Assert.Empty(ollamaSunucusu.Istekler);

        ollamaSunucusu.Metin("Hangi hizmet?");
        Assert.Contains("Hangi hizmet", (await Soyle("m1", "Pamuk için randevu almak istiyorum")).Metin);
        Assert.Contains("Hangi gün", (await Soyle("m1", "genel muayene")).Metin);
        Assert.Contains("saat kaçta", (await Soyle("m1", "yarın")).Metin);
        var kart = (await Soyle("m1", "11")).Oneri!;
        Assert.Equal(("Pamuk", "Genel Muayene", "11:00"), (kart.EvcilHayvan, kart.Hizmet, kart.Saat));
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Baska_uyenin_hayvani_kullanilamaz()
    {
        ollamaSunucusu.Call("asi_takvimi", new { hayvan = "Boncuk" });
        var asilar = await Soyle("m1", "Boncuk'un aşıları");
        Assert.Contains("Hangi hayvanınız", asilar.Metin);
        Assert.DoesNotContain("Boncuk", asilar.Metin);

        ollamaSunucusu.Call("randevu_olustur", RandevuDeseni("Boncuk"));
        Assert.Null((await Soyle("m1", "Boncuk için yarın saat 09:00 muayene")).Oneri);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Model_istegi_kucuktur_ve_kimlik_veya_gizli_bilgi_icermez()
    {
        ollamaSunucusu.Call("hizmetleri_listele", new { });
        Assert.Contains("250,00 ₺", (await Soyle("m1", "klinikte neler yapılıyor")).Metin);
        var istek = Assert.Single(ollamaSunucusu.Istekler); // Mesaj başına tek model çağrısı.
        using var jsonMetni = JsonDocument.Parse(istek);
        Assert.Equal("qwen3:4b-instruct", jsonMetni.RootElement.GetProperty("model").GetString());
        Assert.Equal(0.2, jsonMetni.RootElement.GetProperty("options").GetProperty("temperature").GetDouble());
        Assert.Equal(6, jsonMetni.RootElement.GetProperty("tools").GetArrayLength());
        foreach (var gizli in new[] { "Bearer", "m1@example.test", "password", "SecurityStamp" })
            Assert.DoesNotContain(gizli, istek);
    }

    [Theory]
    [InlineData("Muayene 100 TL.")]
    [InlineData("Randevunuz oluşturuldu.")]
    [InlineData("Saat 10:00 boş.")]
    public async Task Arac_cagrisi_olmayan_bilgiler_gosterilmez(string uydurma)
    {
        ollamaSunucusu.Metin(uydurma);
        Assert.Equal(AsistanServisi.KayitDisiMesaji, (await Soyle("m1", "merhaba")).Metin);
    }

    [Fact]
    public async Task Tibbi_sorular_modeli_cagirmadan_reddedilir()
    {
        Assert.Equal(AsistanServisi.TibbiSoruMesaji, (await Soyle("m1", "Kedim kusuyor, hangi ilacı vereyim?")).Metin);
        Assert.Empty(ollamaSunucusu.Istekler);
    }

    [Fact]
    public async Task Ulasilamayan_ollama_dostca_mesaj_verir()
    {
        ollamaSunucusu.Basarisiz = true;
        Assert.Equal(AsistanServisi.ServisYokMesaji, (await Soyle("m1", "merhaba")).Metin);
    }

    [Fact]
    public async Task Ayni_kullanicinin_es_zamanli_istekleri_reddedilir_ve_gecmis_sinirlanir()
    {
        ollamaSunucusu.Beklet = new TaskCompletionSource();
        ollamaSunucusu.Metin("Merhaba!");
        var birinci = Soyle("m1", "merhaba");
        await ollamaSunucusu.Basladi.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True((await Soyle("m1", "merhaba")).Mesgul);
        ollamaSunucusu.Beklet.SetResult();
        Assert.Equal("Merhaba!", (await birinci).Metin);
        ollamaSunucusu.Beklet = null;

        for (var i = 0; i < 10; i++)
        {
            ollamaSunucusu.Metin("Tamam.");
            await Soyle("m1", "mesaj " + i);
        }
        var durum = await KullaniciOlarak("m1", (asistanServisi, u) => Task.FromResult(asistanServisi.DurumuGetir(u)));
        Assert.Equal(AsistanOturumu.GecmisSiniri, durum.Mesajlar.Count);
        Assert.Empty((await KullaniciOlarak("m2", (asistanServisi, u) => Task.FromResult(asistanServisi.DurumuGetir(u)))).Mesajlar);
    }

    [Fact]
    public void Goreli_tarih_ve_saatler_cozulur()
    {
        var sali = new DateOnly(2026, 12, 15);
        Assert.Equal(sali, TurkceTarihler.YaziyaGoreTarih("Bugün uygun mu", sali));
        Assert.Equal(sali.AddDays(1), TurkceTarihler.YaziyaGoreTarih("YARIN için", sali));
        Assert.Equal(sali.AddDays(2), TurkceTarihler.YaziyaGoreTarih("yarından sonraki gün", sali));
        Assert.Equal(sali.AddDays(7), TurkceTarihler.YaziyaGoreTarih("salı günü", sali));
        Assert.Equal(new DateOnly(2026, 12, 19), TurkceTarihler.YaziyaGoreTarih("cumartesi", sali));
        Assert.Equal(new DateOnly(2026, 12, 21), TurkceTarihler.YaziyaGoreTarih("pazartesi", sali));
        Assert.Equal("14:00", TurkceTarihler.MetindenSaat("yarın saat 14 gibi"));
        Assert.Null(TurkceTarihler.MetindenSaat("18.12.2026 tarihinde"));
        // Gece 00:30'da Türkiye'de gün, UTC'den öndedir.
        var saat = new SabitZaman(new DateTimeOffset(2026, 12, 14, 21, 30, 0, TimeSpan.Zero));
        Assert.Equal(sali, DateOnly.FromDateTime(TurkceTarihler.SimdiGetir(saat)));
    }

    [Fact]
    public void Uc_noktalar_yalnizca_uyeler_icindir()
    {
        var kural = (AuthorizeAttribute)Attribute.GetCustomAttribute(typeof(AsistanController), typeof(AuthorizeAttribute))!;
        Assert.Equal(Roller.Uye, kural.Roles);
    }

    private sealed class SabitZaman(DateTimeOffset simdi) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => simdi;
    }

    private sealed class SahteOllama : HttpMessageHandler
    {
        private object yanit = new { role = "assistant", content = "Merhaba!" };
        public List<string> Istekler { get; } = [];
        public bool Basarisiz { get; set; }
        public TaskCompletionSource? Beklet { get; set; }
        public TaskCompletionSource Basladi { get; } = new();

        public void Metin(string metin) => yanit = new { role = "assistant", content = metin };

        public void Call(string ad, object argumanlar) =>
            yanit = new { role = "assistant", content = "", tool_calls = new[] { new { function = new { name = ad, arguments = argumanlar } } } };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Basarisiz) throw new HttpRequestException("Bağlantı reddedildi.");
            Istekler.Add(await request.Content!.ReadAsStringAsync(cancellationToken));
            Basladi.TrySetResult();
            if (Beklet is not null) await Beklet.Task;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { message = yanit }), Encoding.UTF8, "application/json")
            };
        }
    }
}
