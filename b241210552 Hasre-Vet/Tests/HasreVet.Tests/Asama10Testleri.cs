using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HasreVet.Data;
using HasreVet.Mcp;
using HasreVet.Modeller;
using HasreVet.Servisler;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace HasreVet.Tests;

// Aşama 10: gerçek MCP (JSON-RPC / HTTP) protokolü, yetki, sahiplik, çakışma ve yazma. Geçici SQLite kullanılır.
public sealed class Asama10Testleri : IDisposable
{
    private readonly string veritabaniDosyasi = Path.Combine(AppContext.BaseDirectory, $"hasrevet-s10-{Guid.NewGuid():N}.db");
    private readonly ApplicationDbContext veriBaglami;
    private TestServer? sunucu;
    private IHost? sunucuKonagi;
    private int evcilHayvanId, digerHayvanId, hizmetId, veterinerId;
    private readonly DateOnly day = DateOnly.FromDateTime(DateTime.Today.AddDays(2));
    private const string TestSifresi = "Test-Only-493!";

    public Asama10Testleri()
    {
        veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite($"DataSource={veritabaniDosyasi};Pooling=False").Options);
        veriBaglami.Database.Migrate();
        VeriEkle();
    }

    public void Dispose()
    {
        sunucu?.Dispose();
        sunucuKonagi?.Dispose();
        veriBaglami.Dispose();
        File.Delete(veritabaniDosyasi);
    }

    private void VeriEkle()
    {
        foreach (var id in new[] { "vet1", "vet2", "m1", "m2" })
        {
            var kullanici = new ApplicationUser
            {
                Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(),
                Email = $"{id}@example.test", NormalizedEmail = $"{id}@example.test".ToUpperInvariant(),
                Ad = id, Soyad = "Test", SecurityStamp = Guid.NewGuid().ToString(), LockoutEnabled = true
            };
            kullanici.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(kullanici, TestSifresi);
            veriBaglami.Users.Add(kullanici);
        }
        veriBaglami.Roles.Add(new IdentityRole { Id = "member-role", Name = Roller.Uye, NormalizedName = Roller.Uye.ToUpperInvariant() });
        veriBaglami.UserRoles.AddRange(new IdentityUserRole<string> { UserId = "m1", RoleId = "member-role" },
            new IdentityUserRole<string> { UserId = "m2", RoleId = "member-role" });
        veriBaglami.Roles.Add(new IdentityRole { Id = "vet-role", Name = Roller.Veteriner, NormalizedName = Roller.Veteriner.ToUpperInvariant() });
        veriBaglami.UserRoles.AddRange(new IdentityUserRole<string> { UserId = "vet1", RoleId = "vet-role" },
            new IdentityUserRole<string> { UserId = "vet2", RoleId = "vet-role" });
        var hizmet = new KlinikHizmeti { Ad = "Muayene", SureDakika = 30, Ucret = 250m };
        var veteriner = new Veteriner { KullaniciId = "vet1" };
        var evcilHayvan = new EvcilHayvan { SahipId = "m1", Ad = "Pamuk", Tur = "Kedi" };
        var diger = new EvcilHayvan { SahipId = "m2", Ad = "Boncuk", Tur = "Köpek" };
        veriBaglami.AddRange(hizmet, veteriner, evcilHayvan, diger);
        veriBaglami.Klinikler.Add(new Klinik
        {
            Ad = "Test", Adres = "Adres", Telefon = "0264 000 00 00",
            CalismaSaatleri = Enum.GetValues<DayOfWeek>().Select(d => new KlinikCalismaSaati
            {
                Gun = d, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0)
            }).ToList()
        });
        veriBaglami.SaveChanges();
        evcilHayvanId = evcilHayvan.Id; digerHayvanId = diger.Id; hizmetId = hizmet.Id; veterinerId = veteriner.Id;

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

    // Program başlatılmaz; gerçek MCP endpoint'i ve yetkilendirme kuralı TestServer içinde çalışır.
    private HttpClient Istemci(string? rol = null, string? kullaniciId = null)
    {
        if (sunucu is null)
        {
            sunucuKonagi = new HostBuilder().ConfigureWebHost(webUygulamasi => webUygulamasi
                .UseTestServer()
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
                    hizmetler.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme,
                        o => o.BearerTokenExpiration = TimeSpan.FromMinutes(30));
                    hizmetler.AddAuthorization();
                    hizmetler.AddMcpServer().WithHttpTransport(o => o.Stateless = true).WithTools<HasreVetMcpAraclari>();
                })
                .Configure(uygulama =>
                {
                    uygulama.UseRouting();
                    uygulama.UseAuthentication();
                    uygulama.UseAuthorization();
                    uygulama.UseEndpoints(e => e.HasreVetMcpUcNoktasiniEsle());
            })).Start();
            sunucu = sunucuKonagi.GetTestServer();
        }
        var istemci = sunucu.CreateClient();
        if (rol is not null && kullaniciId is not null)
        {
            // Gerçek Bearer handler/protector kullanılır; sahte HTTP kimlik handler'ı yoktur.
            var kimlik = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.NameIdentifier, kullaniciId), new Claim(ClaimTypes.Role, rol),
                new Claim(new ClaimsIdentityOptions().SecurityStampClaimType,
                    veriBaglami.Users.AsNoTracking().Single(u => u.Id == kullaniciId).SecurityStamp!)
            ], IdentityConstants.BearerScheme));
            var secenekler = sunucu.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>()
                .Get(IdentityConstants.BearerScheme);
            var bilet = new AuthenticationTicket(kimlik, new AuthenticationProperties
            {
                ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30)
            }, IdentityConstants.BearerScheme);
            istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secenekler.BearerTokenProtector.Protect(bilet));
        }
        return istemci;
    }

    private static async Task<HttpResponseMessage> Rpc(HttpClient istemci, string yontem, object? parametreler = null)
    {
        var govde = JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method = yontem, @params = parametreler ?? new { } });
        var istek = new HttpRequestMessage(HttpMethod.Post, HasreVetMcpAraclari.Yol)
        {
            Content = new StringContent(govde, Encoding.UTF8, "application/json")
        };
        istek.Headers.Accept.ParseAdd("application/json");
        istek.Headers.Accept.ParseAdd("text/event-stream");
        return await istemci.SendAsync(istek);
    }

    // Yanıt JSON veya SSE ("data: {...}") olabilir; JSON-RPC sonucu döner.
    private static async Task<JsonElement> SonucuOku(HttpResponseMessage yanit)
    {
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var metin = await yanit.Content.ReadAsStringAsync();
        var jsonMetni = metin.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("data:"))?[5..].Trim() ?? metin;
        return JsonDocument.Parse(jsonMetni).RootElement.GetProperty("result").Clone();
    }

    private async Task<(bool IsError, string Text)> Call(HttpClient istemci, string arac, object args)
    {
        var sonuc = await SonucuOku(await Rpc(istemci, "tools/call", new { name = arac, arguments = args }));
        var hataVarMi = sonuc.TryGetProperty("isError", out var e) && e.GetBoolean();
        return (hataVarMi, sonuc.GetProperty("content")[0].GetProperty("text").GetString()!);
    }

    private object RandevuArgumanlari(int evcilHayvan, string saat = "09:00") => new
    {
        petId = evcilHayvan, serviceId = hizmetId, veterinarianId = veterinerId, date = day.ToString("yyyy-MM-dd"), time = saat
    };

    [Fact]
    public async Task Sifreyle_giris_mcpyi_baslatir_ve_token_kimligiyle_randevu_alir()
    {
        using var istemci = Istemci();
        using var yanit = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = "m1@example.test", password = TestSifresi });
        Assert.Equal(HttpStatusCode.OK, yanit.StatusCode);
        var token = await yanit.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1800, token.GetProperty("expiresIn").GetInt32());
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("accessToken").GetString());
        var baslatilan = await SonucuOku(await Rpc(istemci, "initialize", new
        {
            protocolVersion = "2025-11-25", capabilities = new { }, clientInfo = new { name = "HasreVetTests", version = "1.0" }
        }));
        Assert.True(baslatilan.TryGetProperty("serverInfo", out _));
        Assert.False((await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId))).IsError);
        Assert.True((await Call(istemci, "randevu_olustur", RandevuArgumanlari(digerHayvanId, "10:00"))).IsError);
        Assert.Equal(evcilHayvanId, (await veriBaglami.Randevular.AsNoTracking().SingleAsync()).EvcilHayvanId);
    }

    [Fact]
    public async Task Sifreyle_dogrulanan_uyeler_ardisik_isteklerde_sahipligi_korur()
    {
        using var birinci = Istemci();
        using var ikinci = Istemci();
        foreach (var (istemci, eposta) in new[] { (birinci, "m1@example.test"), (ikinci, "m2@example.test") })
        {
            using var giris = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = eposta, password = TestSifresi });
            Assert.Equal(HttpStatusCode.OK, giris.StatusCode);
            var token = await giris.Content.ReadFromJsonAsync<JsonElement>();
            istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("accessToken").GetString());
            var baslatilan = await SonucuOku(await Rpc(istemci, "initialize", new
            {
                protocolVersion = "2025-11-25", capabilities = new { },
                clientInfo = new { name = "HasreVetOwnershipTests", version = "1.0" }
            }));
            istemci.DefaultRequestHeaders.Add("MCP-Protocol-Version", baslatilan.GetProperty("protocolVersion").GetString());
            using var bildirim = new HttpRequestMessage(HttpMethod.Post, HasreVetMcpAraclari.Yol)
            {
                Content = JsonContent.Create(new { jsonrpc = "2.0", method = "notifications/initialized" })
            };
            bildirim.Headers.Accept.ParseAdd("application/json, text/event-stream");
            using var bildirilen = await istemci.SendAsync(bildirim);
            Assert.Equal(HttpStatusCode.Accepted, bildirilen.StatusCode);
        }

        Assert.False((await Call(birinci, "asi_takvimi", new { petId = evcilHayvanId })).IsError);
        Assert.True((await Call(ikinci, "asi_takvimi", new { petId = evcilHayvanId })).IsError);
        Assert.True((await Call(birinci, "randevu_olustur", RandevuArgumanlari(digerHayvanId))).IsError);
        Assert.False((await Call(ikinci, "randevu_olustur", RandevuArgumanlari(digerHayvanId))).IsError);
        Assert.True((await Call(birinci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId))).IsError);
        Assert.False((await Call(birinci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId, "10:00"))).IsError);
        Assert.True((await Call(ikinci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId, "11:00"))).IsError);
        var kaydedilen = await veriBaglami.Randevular.AsNoTracking().OrderBy(randevu => randevu.BaslangicZamani).ToListAsync();
        Assert.Equal(new[] { digerHayvanId, evcilHayvanId }, kaydedilen.Select(randevu => randevu.EvcilHayvanId));
        Assert.All(kaydedilen, randevu => Assert.Equal(RandevuDurumu.Beklemede, randevu.Durum));
    }

    [Fact]
    public async Task Giris_hatali_sifreyi_reddeder_ve_tekrarlanan_hatalarda_kilitler()
    {
        using var istemci = Istemci();
        for (var i = 0; i < 5; i++)
        {
            using var basarisiz = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = "m1@example.test", password = "wrong-password" });
            Assert.Equal(HttpStatusCode.Unauthorized, basarisiz.StatusCode);
        }
        using var kilitli = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = "m1@example.test", password = TestSifresi });
        Assert.Equal(HttpStatusCode.Unauthorized, kilitli.StatusCode);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Gecersiz_suresi_dolmus_ve_cerez_kimlik_bilgileri_reddedilir()
    {
        using var istemci = Istemci();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        using var gecersiz = await Rpc(istemci, "tools/list");
        Assert.Equal(HttpStatusCode.Unauthorized, gecersiz.StatusCode);
        var secenekler = sunucu!.Services.GetRequiredService<IOptionsMonitor<BearerTokenOptions>>().Get(IdentityConstants.BearerScheme);
        var suresiDolmus = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "m1"), new Claim(ClaimTypes.Role, Roller.Uye)
        ], IdentityConstants.BearerScheme)), new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1) }, IdentityConstants.BearerScheme);
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secenekler.BearerTokenProtector.Protect(suresiDolmus));
        using var suresiDolmusYanit = await Rpc(istemci, "tools/list");
        Assert.Equal(HttpStatusCode.Unauthorized, suresiDolmusYanit.StatusCode);
        istemci.DefaultRequestHeaders.Authorization = null;
        var cerezSecenekleri = sunucu.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        var cerezBileti = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, "m1"), new Claim(ClaimTypes.Role, Roller.Uye)
        ], IdentityConstants.ApplicationScheme)), new AuthenticationProperties
        {
            IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30)
        }, IdentityConstants.ApplicationScheme);
        istemci.DefaultRequestHeaders.Add("Cookie", $"{cerezSecenekleri.Cookie.Name}={cerezSecenekleri.TicketDataFormat.Protect(cerezBileti)}");
        using var cerezYaniti = await Rpc(istemci, "tools/list");
        Assert.Equal(HttpStatusCode.Unauthorized, cerezYaniti.StatusCode);
    }

    [Fact]
    public async Task Dogrulanmis_bilinmeyen_rol_yazmadan_yasaklanir()
    {
        using var istemci = Istemci("UnknownRole", "m1");
        using var yanit = await Rpc(istemci, "tools/call", new { name = "randevu_olustur", arguments = RandevuArgumanlari(evcilHayvanId) });
        Assert.Equal(HttpStatusCode.Forbidden, yanit.StatusCode);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Yalnizca_sifreli_giris_iki_adimli_dogrulamayi_atlayamaz()
    {
        var kullanici = await veriBaglami.Users.SingleAsync(u => u.Id == "m1");
        kullanici.TwoFactorEnabled = true;
        await veriBaglami.SaveChangesAsync();
        using var istemci = Istemci();
        using var yanit = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = "m1@example.test", password = TestSifresi });
        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
    }

    [Fact]
    public async Task Anonim_istekler_yetkisizdir_ve_hicbir_sey_yazmaz()
    {
        using var istemci = Istemci();
        using var yanit = await Rpc(istemci, "tools/call", new { name = "randevu_olustur", arguments = RandevuArgumanlari(evcilHayvanId) });
        Assert.Equal(HttpStatusCode.Unauthorized, yanit.StatusCode);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Araclar_listelenir_ve_asla_sahip_idsi_istemez()
    {
        using var istemci = Istemci(Roller.Uye, "m1");
        var araclar = (await SonucuOku(await Rpc(istemci, "tools/list"))).GetProperty("tools").EnumerateArray().ToList();
        Assert.Equal(["asi_takvimi", "hayvanlarimi_listele", "hizmetleri_listele", "randevu_olustur", "uygun_saatler",
                "veterinerleri_listele"],
            araclar.Select(t => t.GetProperty("name").GetString()!).OrderBy(n => n));
        foreach (var arac in araclar)
        {
            var adlar = arac.GetProperty("inputSchema").GetProperty("properties").EnumerateObject().Select(p => p.Name.ToLowerInvariant());
            Assert.DoesNotContain(adlar, n => n.Contains("owner") || n.Contains("user"));
        }
    }

    [Fact]
    public async Task Uye_yalnizca_kendi_hayvanlarini_listeler_ve_kesfedilen_idlerle_randevu_alir()
    {
        using var istemci = Istemci(Roller.Uye, "m1");
        async Task<JsonElement[]> List(string arac, string ozellik) =>
            JsonDocument.Parse((await Call(istemci, arac, new { })).Text).RootElement.GetProperty(ozellik).EnumerateArray().ToArray();

        var evcilHayvan = Assert.Single(await List("hayvanlarimi_listele", "pets"));
        Assert.Equal(evcilHayvanId, evcilHayvan.GetProperty("id").GetInt32());
        Assert.Equal("Pamuk", evcilHayvan.GetProperty("name").GetString());

        var hizmet = Assert.Single(await List("hizmetleri_listele", "services"));
        Assert.Equal("Muayene", hizmet.GetProperty("name").GetString());
        Assert.Equal(30, hizmet.GetProperty("durationMinutes").GetInt32());
        Assert.Equal(250m, hizmet.GetProperty("price").GetDecimal());

        var veteriner = Assert.Single(await List("veterinerleri_listele", "veterinarians"));
        Assert.Equal("vet1 Test", veteriner.GetProperty("name").GetString());
        Assert.Equal(JsonValueKind.Array, veteriner.GetProperty("specialties").ValueKind);
        Assert.Equal(hizmetId, Assert.Single(veteriner.GetProperty("services").EnumerateArray()).GetProperty("id").GetInt32());
        Assert.False(veteriner.TryGetProperty("email", out _));

        var alinanRandevu = await Call(istemci, "randevu_olustur", new
        {
            petId = evcilHayvan.GetProperty("id").GetInt32(), serviceId = hizmet.GetProperty("id").GetInt32(),
            veterinarianId = veteriner.GetProperty("id").GetInt32(), date = day.ToString("yyyy-MM-dd"), time = "09:00"
        });
        Assert.False(alinanRandevu.IsError);
    }

    [Fact]
    public async Task Uye_olmayan_hayvanlari_listeleyemez()
    {
        using var istemci = Istemci(Roller.Veteriner, "vet1");
        Assert.True((await Call(istemci, "hayvanlarimi_listele", new { })).IsError);
        Assert.False((await Call(istemci, "hizmetleri_listele", new { })).IsError);
    }

    [Fact]
    public async Task Uye_kendi_hayvaninin_saatlerini_ve_asilarini_gorur()
    {
        using var istemci = Istemci(Roller.Uye, "m1");
        var saatler = await Call(istemci, "uygun_saatler", new { serviceId = hizmetId, veterinarianId = veterinerId, petId = evcilHayvanId, date = day.ToString("yyyy-MM-dd") });
        Assert.False(saatler.IsError);
        Assert.Contains("09:00", saatler.Text);
        var takvim = await Call(istemci, "asi_takvimi", new { petId = evcilHayvanId });
        Assert.False(takvim.IsError);
        Assert.Contains("Kuduz", takvim.Text);
    }

    [Fact]
    public async Task Baska_uye_yabanci_hayvani_okuyamaz_veya_icin_randevu_alamaz()
    {
        using var istemci = Istemci(Roller.Uye, "m2");
        Assert.True((await Call(istemci, "asi_takvimi", new { petId = evcilHayvanId })).IsError);
        Assert.True((await Call(istemci, "uygun_saatler", new { serviceId = hizmetId, veterinarianId = veterinerId, petId = evcilHayvanId, date = day.ToString("yyyy-MM-dd") })).IsError);
        Assert.True((await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId))).IsError);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Hasta_iliskisi_olmayan_veteriner_randevu_alamaz_asi_okuyamaz()
    {
        using var istemci = Istemci(Roller.Veteriner, "vet2");
        Assert.True((await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId))).IsError);
        Assert.True((await Call(istemci, "asi_takvimi", new { petId = evcilHayvanId })).IsError);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Fact]
    public async Task Uye_kendi_hayvanini_beklemede_alir_ve_cakisma_reddedilir()
    {
        using var istemci = Istemci(Roller.Uye, "m1");
        var birinci = await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId));
        Assert.False(birinci.IsError);
        var kaydedilen = await veriBaglami.Randevular.AsNoTracking().SingleAsync();
        Assert.Equal(evcilHayvanId, kaydedilen.EvcilHayvanId);
        Assert.Equal(RandevuDurumu.Beklemede, kaydedilen.Durum);
        Assert.Equal(day.ToDateTime(new TimeOnly(9, 0)), kaydedilen.BaslangicZamani);

        // Aynı saat tekrar ve çakışan saat (09:15) reddedilir; yeni kayıt yazılmaz.
        Assert.True((await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId))).IsError);
        using var diger = Istemci(Roller.Uye, "m2");
        Assert.True((await Call(diger, "randevu_olustur", RandevuArgumanlari(digerHayvanId, "09:15"))).IsError);
        Assert.Equal(1, await veriBaglami.Randevular.CountAsync());

        // Dolu saat artık uygun_saatler listesinde yoktur.
        var saatler = await Call(istemci, "uygun_saatler", new { serviceId = hizmetId, veterinarianId = veterinerId, petId = evcilHayvanId, date = day.ToString("yyyy-MM-dd") });
        Assert.DoesNotContain("\"09:00\"", saatler.Text);
    }

    [Fact]
    public async Task Gecersiz_girdi_yazmadan_reddedilir()
    {
        using var istemci = Istemci(Roller.Uye, "m1");
        Assert.True((await Call(istemci, "randevu_olustur", RandevuArgumanlari(evcilHayvanId, "25:99"))).IsError);
        Assert.True((await Call(istemci, "randevu_olustur", new { petId = evcilHayvanId, serviceId = hizmetId, veterinarianId = veterinerId, date = "2020-01-01", time = "09:00" })).IsError);
        Assert.True((await Call(istemci, "randevu_olustur", new { petId = evcilHayvanId, serviceId = 99999, veterinarianId = veterinerId, date = day.ToString("yyyy-MM-dd"), time = "09:00" })).IsError);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }

    [Theory]
    [InlineData("password")]
    [InlineData("role-added")]
    [InlineData("role-removed")]
    [InlineData("deleted")]
    public async Task Hesap_degisikliklerinden_sonra_token_reddedilir(string degisiklik)
    {
        var kullaniciId = degisiklik == "deleted" ? "vet2" : "m1";
        using var istemci = Istemci();
        using var giris = await istemci.PostAsJsonAsync("/mcp-auth/token", new { email = $"{kullaniciId}@example.test", password = TestSifresi });
        var token = await giris.Content.ReadFromJsonAsync<JsonElement>();
        istemci.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("accessToken").GetString());
        using var once = await Rpc(istemci, "tools/list");
        Assert.Equal(HttpStatusCode.OK, once.StatusCode);

        using (var kapsam = sunucu!.Services.CreateScope())
        {
            var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var kullanici = (await kullanicilar.FindByIdAsync(kullaniciId))!;
            var sonuc = degisiklik switch
            {
                "password" => await kullanicilar.ChangePasswordAsync(kullanici, TestSifresi, "New-Only-582!"),
                "role-added" => await kullanicilar.AddToRoleAsync(kullanici, Roller.Veteriner),
                "role-removed" => await kullanicilar.RemoveFromRoleAsync(kullanici, Roller.Uye),
                _ => await kullanicilar.DeleteAsync(kullanici)
            };
            Assert.True(sonuc.Succeeded);
        }

        using var sonra = await Rpc(istemci, "tools/call", new { name = "randevu_olustur", arguments = RandevuArgumanlari(evcilHayvanId) });
        Assert.Equal(HttpStatusCode.Unauthorized, sonra.StatusCode);
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
    }
}
