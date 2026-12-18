using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HasreVet.E2E;

[CollectionDefinition("app")]
public sealed class UygulamaKoleksiyonu : ICollectionFixture<UygulamaSabitesi>;

// Ziyaretçi sayfaları, giriş/kayıt, profil ve hesap işlemleri.
[Collection("app")]
public sealed class GenelVeHesapTestleri(UygulamaSabitesi uygulama)
{
    [Fact]
    public async Task Ana_sayfa_menu_baglantilari_ve_dugmeleri_calisir()
    {
        await using var oturum = await Oturum.AcAsync(uygulama);
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/");
        await oturum.SiteDuzeniniBeklerAsync("Ana Sayfa");

        foreach (var (metin, anchor) in new[] { ("Hizmetlerimiz", "hizmetler"), ("Hekimlerimiz", "hekimler"),
            ("Hakkımızda", "hakkimizda"), ("İletişim", "iletisim") })
        {
            await sayfa.Locator(".app-navbar").GetByRole(AriaRole.Link, new() { Name = metin }).ClickAsync();
            await Expect(sayfa.Locator("#" + anchor)).ToBeInViewportAsync();
        }

        // Sayfadaki bütün site içi bağlantılar açılabilmeli.
        var baglantilar = await sayfa.EvaluateAsync<string[]>(
            "() => [...new Set([...document.querySelectorAll('a[href^=\"/\"]')].map(a => a.getAttribute('href')))]");
        foreach (var baglanti in baglantilar) await oturum.GitAsync(baglanti);
        await oturum.GitAsync("/");
        foreach (var anchor in await sayfa.EvaluateAsync<string[]>(
                     "() => [...document.querySelectorAll('a[href^=\"#\"]')].map(a => a.getAttribute('href'))"))
            Assert.Equal(1, await sayfa.Locator(anchor).CountAsync());

        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Hizmetleri İncele" }).ClickAsync();
        await Expect(sayfa.Locator("#hizmetler")).ToBeInViewportAsync();
        await sayfa.Locator(".hero").GetByRole(AriaRole.Link, new() { Name = "Randevu Al" }).ClickAsync();
        await Expect(sayfa).ToHaveURLAsync(new System.Text.RegularExpressions.Regex("/Account/Login"));
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Kayıt olun" }).ClickAsync();
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Giriş yapın" }).ClickAsync();
        await sayfa.Locator(".auth-visual .brand").ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Ana Sayfa");
        await sayfa.Locator(".app-navbar").GetByRole(AriaRole.Link, new() { Name = "Giriş Yap" }).ClickAsync();
        await Expect(sayfa.Locator(".auth-wrapper")).ToBeVisibleAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Giris_ve_kayit_hatali_girdiyi_reddeder()
    {
        await using var oturum = await Oturum.AcAsync(uygulama);
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/Account/Login");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("zorunlu");
        await sayfa.FillAsync("#Eposta", "yok@example.test");
        await sayfa.FillAsync("#Sifre", "Yanlis-Sifre-1!");
        await sayfa.ClickAsync("[data-toggle-password='#Sifre']");
        await Expect(sayfa.Locator("#Sifre")).ToHaveAttributeAsync("type", "text");
        await sayfa.ClickAsync("[data-toggle-password='#Sifre']");
        await Expect(sayfa.Locator("#Sifre")).ToHaveAttributeAsync("type", "password");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("E-posta veya şifre hatalı.");

        await oturum.GitAsync("/Account/Register");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("E-posta zorunludur.");
        await sayfa.FillAsync("#Eposta", "bozuk");
        await sayfa.FillAsync("#TelefonNumarasi", "abc");
        await sayfa.FillAsync("#Sifre", "kisa");
        await sayfa.FillAsync("#SifreTekrari", "farkli");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("Geçerli bir e-posta adresi giriniz.");
        await oturum.HataBeklerAsync("Şifreler eşleşmiyor.");
        await oturum.EkranGoruntusuAlAsync("desktop-register-errors");
        await oturum.IstemciDogrulamasizGonderAsync("main form");
        await oturum.HataBeklerAsync("Şifreler eşleşmiyor.");

        // Aynı e-posta ile ikinci kayıt
        await oturum.GitAsync("/Account/Register");
        await sayfa.FillAsync("#Ad", "Tekrar");
        await sayfa.FillAsync("#Soyad", "Kayıt");
        await sayfa.FillAsync("#TelefonNumarasi", "05554443322");
        await sayfa.FillAsync("#Eposta", UygulamaSabitesi.UyeEposta);
        await sayfa.FillAsync("#Sifre", UygulamaSabitesi.Sifre);
        await sayfa.FillAsync("#SifreTekrari", UygulamaSabitesi.Sifre);
        await sayfa.ClickAsync("main button[type=submit]");
        await Expect(sayfa.Locator(".alert-danger")).ToBeVisibleAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Her_rol_kendi_paneline_girer_ve_cikis_yapar()
    {
        foreach (var (eposta, adres, yonetici) in new[] { (UygulamaSabitesi.YoneticiEposta, "/Admin", true),
            (UygulamaSabitesi.VeterinerEposta, "/Veterinarian", false), (UygulamaSabitesi.UyeEposta, "/Member", false) })
        {
            await using var oturum = await Oturum.GirisYapAsync(uygulama, eposta);
            Assert.EndsWith(adres, oturum.Sayfa.Url);
            if (yonetici) await oturum.YoneticiDuzeniniBeklerAsync("Genel Bakış");
            else await oturum.SiteDuzeniniBeklerAsync("Panelim");

            // Girişli kullanıcı giriş/kayıt ekranına dönerse paneline yönlendirilir.
            await oturum.GitAsync("/Account/Register");
            Assert.EndsWith(adres, oturum.Sayfa.Url);

            await oturum.Sayfa.ClickAsync("button:has-text('Çıkış')");
            await oturum.Sayfa.WaitForURLAsync("**/Account/Login");
            await oturum.GitAsync(adres);
            Assert.Contains("/Account/Login", oturum.Sayfa.Url);
            oturum.SaglikliOldugunuDogrula();
        }
    }

    [Fact]
    public async Task Profil_sifre_degisikligi_ve_hesap_silme()
    {
        const string eposta = "gecici.e2e@example.test";
        const string yeniSifre = "Yeni-Sifre-582!";
        await using var oturum = await Oturum.AcAsync(uygulama);
        var sayfa = oturum.Sayfa;
        await oturum.KayitOlAsync(eposta, "Geçici", "Üye");

        await sayfa.Locator(".app-navbar").GetByRole(AriaRole.Link, new() { Name = "Profilim" }).ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Profilim");
        await sayfa.FillAsync("#Ad", "");
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("zorunlu");
        await sayfa.FillAsync("#Ad", "Güncel");
        await sayfa.PressAsync("#Ad", "Tab");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        await Expect(sayfa.Locator("#Ad")).ToHaveValueAsync("Güncel");

        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Şifre Değiştir" }).ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Profilim");
        await sayfa.FillAsync("#MevcutSifre", "Yanlis-Sifre-1!");
        await sayfa.FillAsync("#YeniSifre", yeniSifre);
        await sayfa.FillAsync("#SifreTekrari", yeniSifre);
        await sayfa.ClickAsync("main button[type=submit]");
        await Expect(sayfa.Locator(".alert-danger")).ToBeVisibleAsync();
        await sayfa.FillAsync("#MevcutSifre", UygulamaSabitesi.Sifre);
        await sayfa.FillAsync("#YeniSifre", yeniSifre);
        await sayfa.FillAsync("#SifreTekrari", yeniSifre);
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.BasariBeklerAsync();

        await sayfa.FillAsync("input[name=password]", "Yanlis-Sifre-1!");
        await sayfa.ClickAsync("button:has-text('Hesabımı Sil')");
        await oturum.HataBeklerAsync("şifrenizi doğru girmelisiniz");
        await sayfa.FillAsync("input[name=password]", yeniSifre);
        await sayfa.ClickAsync("button:has-text('Hesabımı Sil')");
        await sayfa.WaitForURLAsync("**/Account/Login");
        await sayfa.FillAsync("#Eposta", eposta);
        await sayfa.FillAsync("#Sifre", yeniSifre);
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("E-posta veya şifre hatalı.");
        oturum.SaglikliOldugunuDogrula();
    }
}
