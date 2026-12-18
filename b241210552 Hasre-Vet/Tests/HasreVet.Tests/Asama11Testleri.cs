using HasreVet.Data;
using HasreVet.Modeller;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HasreVet.Tests;

// Örnek veri tekrarı: geçici bellek içi SQLite kullanılır.
public sealed class Asama11Testleri
{
    [Fact]
    public async Task Ornek_veriler_mevcut_uyelere_yetki_vermez_ve_yeni_yonetici_tek_kez_olusturulur()
    {
        using var baglanti = new SqliteConnection("DataSource=:memory:");
        await baglanti.OpenAsync();
        var hizmetler = new ServiceCollection();
        hizmetler.AddLogging();
        hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
        hizmetler.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(baglanti));
        hizmetler.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        using var saglayici = hizmetler.BuildServiceProvider();
        using var kapsam = saglayici.CreateScope();
        var servisler = kapsam.ServiceProvider;
        await servisler.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        var ayarlar = new ConfigurationBuilder().AddInMemoryCollection().Build();
        await BaslangicVerisi.BaslatAsync(servisler, ayarlar, true);
        var hesaplar = servisler.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var adres in new[] { "test@sakarya.edu.tr", "vet-1@hasrevet.example" })
        {
            var uye = new ApplicationUser { Email = adres, UserName = adres, Ad = "Test", Soyad = "Üye" };
            Assert.True((await hesaplar.CreateAsync(uye)).Succeeded);
            Assert.True((await hesaplar.AddToRoleAsync(uye, Roller.Uye)).Succeeded);
        }
        ayarlar["Seed:StudentNumber"] = "test";
        ayarlar["Seed:AdminPassword"] = Guid.NewGuid().ToString("N");
        await BaslangicVerisi.BaslatAsync(servisler, ayarlar, true);
        await DemoVeri.BaslatAsync(servisler);
        Assert.Empty(await hesaplar.GetUsersInRoleAsync(Roller.Yonetici));
        var mevcut = await hesaplar.FindByEmailAsync("vet-1@hasrevet.example");
        Assert.False(await hesaplar.IsInRoleAsync(mevcut!, Roller.Veteriner));
        Assert.False(await servisler.GetRequiredService<ApplicationDbContext>().Veterinerler.AnyAsync(v => v.KullaniciId == mevcut!.Id));
        ayarlar["Seed:StudentNumber"] = "yeni";
        await BaslangicVerisi.BaslatAsync(servisler, ayarlar, true);
        await BaslangicVerisi.BaslatAsync(servisler, ayarlar, true);
        Assert.Equal("yeni@sakarya.edu.tr", Assert.Single(await hesaplar.GetUsersInRoleAsync(Roller.Yonetici)).Email);
    }

    [Fact]
    public async Task Yeni_veritabani_iki_kez_bekleyen_model_degisikligi_olmadan_tasinir()
    {
        using var baglanti = new SqliteConnection("DataSource=:memory:");
        await baglanti.OpenAsync();
        using var veriBaglami = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(baglanti).Options);

        Assert.False(veriBaglami.Database.HasPendingModelChanges());
        await veriBaglami.Database.MigrateAsync();
        var migrationlar = (await veriBaglami.Database.GetAppliedMigrationsAsync()).ToArray();
        Assert.NotEmpty(migrationlar);
        await veriBaglami.Database.MigrateAsync();
        Assert.Equal(migrationlar, (await veriBaglami.Database.GetAppliedMigrationsAsync()).ToArray());
        Assert.Empty(await veriBaglami.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await veriBaglami.Randevular.CountAsync());
        Assert.Equal(0, await veriBaglami.MuayeneNotlari.CountAsync());
        Assert.Equal(0, await veriBaglami.AsiKayitlari.CountAsync());
        Assert.Empty(await veriBaglami.Veterinerler.Select(veteriner => veteriner.FotografYolu).ToListAsync());
    }

    [Fact]
    public async Task Rol_ve_demo_verileri_kapsamlar_arasi_tekrarlanir_ve_klinik_duzenlemelerini_korur()
    {
        using var baglanti = new SqliteConnection("DataSource=:memory:");
        await baglanti.OpenAsync();
        var hizmetler = new ServiceCollection();
        hizmetler.AddLogging();
        hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
        hizmetler.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(baglanti));
        hizmetler.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        using var saglayici = hizmetler.BuildServiceProvider();
        // No configuration providers: neither user-secrets nor application settings are read.
        var yapilandirma = new ConfigurationBuilder().Build();
        using (var birinci = saglayici.CreateScope())
        {
            var veriBaglami = birinci.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await veriBaglami.Database.MigrateAsync();
            await BaslangicVerisi.BaslatAsync(birinci.ServiceProvider, yapilandirma, true);
            await DemoVeri.BaslatAsync(birinci.ServiceProvider);
            (await veriBaglami.Klinikler.SingleAsync()).Ad = "Düzenlenen Klinik";
            await veriBaglami.SaveChangesAsync();
            var kullanicilar = birinci.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var veteriner = await kullanicilar.FindByEmailAsync("vet-1@hasrevet.example");
            Assert.True((await kullanicilar.RemoveFromRoleAsync(veteriner!, Roller.Veteriner)).Succeeded);
        }

        using var ikinci = saglayici.CreateScope();
        await BaslangicVerisi.BaslatAsync(ikinci.ServiceProvider, yapilandirma, true);
        await DemoVeri.BaslatAsync(ikinci.ServiceProvider);
        var db = ikinci.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(3, await db.Roles.CountAsync());
        Assert.Equal(3, await db.Users.CountAsync());
        Assert.Equal(3, await db.UserRoles.CountAsync());
        Assert.Equal(3, await db.Veterinerler.CountAsync());
        Assert.Equal(6, await db.Uzmanliklar.CountAsync());
        Assert.Equal(6, await db.KlinikHizmetleri.CountAsync());
        Assert.Equal(7, await db.KlinikCalismaSaatleri.CountAsync());
        Assert.Equal("Düzenlenen Klinik", (await db.Klinikler.SingleAsync()).Ad);
        var yonetici = ikinci.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        foreach (var kullanici in await db.Users.ToListAsync())
        {
            Assert.True(await yonetici.IsInRoleAsync(kullanici, Roller.Veteriner));
            Assert.False(await yonetici.IsInRoleAsync(kullanici, Roller.Yonetici));
            Assert.False(await yonetici.HasPasswordAsync(kullanici));
        }
    }

    [Fact]
    public async Task Demo_verisi_kismi_calismayi_tamamlar_ve_rolu_kopya_olmadan_onarir()
    {
        using var baglanti = new SqliteConnection("DataSource=:memory:");
        baglanti.Open();
        var hizmetler = new ServiceCollection();
        hizmetler.AddLogging();
        hizmetler.AddDataProtection().UseEphemeralDataProtectionProvider();
        hizmetler.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(baglanti));
        hizmetler.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>().AddDefaultTokenProviders();
        using var saglayici = hizmetler.BuildServiceProvider();
        using var kapsam = saglayici.CreateScope();
        var veriBaglami = kapsam.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await veriBaglami.Database.MigrateAsync();
        Assert.True((await kapsam.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>()
            .CreateAsync(new IdentityRole(Roller.Veteriner))).Succeeded);

        // Kısmi başarısızlık: hesap var, rolü ve hekim kaydı yok.
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.True((await kullanicilar.CreateAsync(new ApplicationUser { UserName = "vet-1@hasrevet.example", Email = "vet-1@hasrevet.example", Ad = "Defne", Soyad = "Aksoy" })).Succeeded);

        await DemoVeri.BaslatAsync(kapsam.ServiceProvider);
        await DemoVeri.BaslatAsync(kapsam.ServiceProvider);

        Assert.Equal(3, await veriBaglami.Veterinerler.CountAsync());
        Assert.Equal(1, await veriBaglami.Klinikler.CountAsync());
        Assert.Equal(6, await veriBaglami.KlinikHizmetleri.CountAsync());
        var veteriner1 = await kullanicilar.FindByEmailAsync("vet-1@hasrevet.example");
        Assert.True(await kullanicilar.IsInRoleAsync(veteriner1!, Roller.Veteriner));
    }
}
