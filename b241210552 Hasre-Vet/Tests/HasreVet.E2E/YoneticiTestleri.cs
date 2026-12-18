using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HasreVet.E2E;

// Yönetim paneli: menüler, layout ve CRUD ekranları.
[Collection("app")]
public sealed class YoneticiTestleri(UygulamaSabitesi uygulama)
{
    private Task<Oturum> Yonetici() => Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.YoneticiEposta);

    [Fact]
    public async Task Her_kenar_cubugu_ogesi_yonetici_duzenini_korur()
    {
        await using var oturum = await Yonetici();
        var sayfa = oturum.Sayfa;
        foreach (var (menu, adres) in new[] { ("Genel Bakış", "/Admin"), ("Randevular", "/Appointments"),
            ("Hizmetler", "/AdminServices"), ("Veterinerler", "/AdminVeterinarians"),
            ("Uzmanlıklar", "/AdminSpecialties"), ("Klinik Ayarları", "/AdminClinic"), ("Aşı Yönetimi", "/Vaccinations") })
        {
            await sayfa.Locator("#adminMenu").GetByRole(AriaRole.Link, new() { Name = menu }).ClickAsync();
            await sayfa.WaitForURLAsync("**" + adres);
            await oturum.YoneticiDuzeniniBeklerAsync(menu);
            await oturum.GorselleriKontrolEtAsync();
            await oturum.EkranGoruntusuAlAsync("desktop-admin" + adres.Replace('/', '-'));
        }

        foreach (var (adres, menu) in new[] { ("/Appointments/Create", "Randevular"), ("/AdminServices/Create", "Hizmetler"),
            ("/AdminVeterinarians/Create", "Veterinerler"), ("/AdminSpecialties/Create", "Uzmanlıklar") })
        {
            await oturum.GitAsync(adres);
            await oturum.YoneticiDuzeniniBeklerAsync(menu);
        }

        await sayfa.Locator("#adminMenu").GetByRole(AriaRole.Link, new() { Name = "Profilim" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Profilim");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Şifre Değiştir" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Profilim");
        await oturum.GitAsync("/Member", 403);
        await oturum.YoneticiDuzeniniBeklerAsync(null);
        await oturum.GitAsync("/Admin");
        await sayfa.Locator("#adminMenu").GetByRole(AriaRole.Link, new() { Name = "Siteyi Görüntüle" }).ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Ana Sayfa");
        await sayfa.Locator(".app-navbar").GetByRole(AriaRole.Link, new() { Name = "Panelim" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Genel Bakış");
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Hizmet_ekle_ara_duzenle_sil()
    {
        await using var oturum = await Yonetici();
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/AdminServices");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Yeni Hizmet" }).ClickAsync();
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("Hizmet adı zorunludur.");
        await sayfa.FillAsync("#Ad", "E2E Hizmet");
        await sayfa.FillAsync("#SureDakika", "2");
        await sayfa.FillAsync("#Ucret", "-1");
        await oturum.IstemciDogrulamasizGonderAsync("main form");
        await oturum.HataBeklerAsync("Süre 5 ile 480");
        await sayfa.FillAsync("#SureDakika", "30");
        await sayfa.FillAsync("#Ucret", "250.50");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();

        await sayfa.FillAsync("input[name=q]", "E2E Hizmet");
        await sayfa.ClickAsync("button:has-text('Ara')");
        await Expect(sayfa.Locator("tbody tr")).ToHaveCountAsync(1);
        await Expect(sayfa.Locator("tbody tr")).ToContainTextAsync("250,50");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle: E2E Hizmet" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Hizmetler");
        // Düzenleme ekranı mevcut ücreti kaybetmemeli.
        await Expect(sayfa.Locator("#Ucret")).ToHaveValueAsync(new System.Text.RegularExpressions.Regex("^250[.]50?$"));
        await sayfa.FillAsync("#Aciklama", "Açıklama güncellendi");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();

        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil: E2E Hizmet" }).ClickAsync();
        await sayfa.ClickAsync("#confirmModal button:has-text('Vazgeç')");
        await Expect(sayfa.Locator("#confirmModal")).ToBeHiddenAsync();
        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil: E2E Hizmet" }).ClickAsync();
        await oturum.OnaylaAsync();
        await oturum.BasariBeklerAsync();
        await oturum.GitAsync("/AdminServices?q=E2E+Hizmet");
        await oturum.HataBeklerAsync("Gösterilecek hizmet bulunamadı.");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Temizle" }).ClickAsync();
        await Expect(sayfa.Locator("tbody tr").First).ToBeVisibleAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Uzmanlik_ekle_tekrar_duzenle_sil()
    {
        await using var oturum = await Yonetici();
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/AdminSpecialties/Create");
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("Uzmanlık adı zorunludur.");
        await sayfa.FillAsync("#Ad", "E2E Uzmanlık");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        await oturum.GitAsync("/AdminSpecialties/Create");
        await sayfa.FillAsync("#Ad", "E2E Uzmanlık");
        await oturum.KaydetAsync();
        await Expect(sayfa.Locator(".alert-danger")).ToBeVisibleAsync();
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Vazgeç" }).ClickAsync();
        await oturum.GitAsync("/AdminSpecialties?q=E2E");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle: E2E Uzmanlık" }).ClickAsync();
        await sayfa.FillAsync("#Ad", "E2E Uzmanlık 2");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        await oturum.GitAsync("/AdminSpecialties?q=E2E");
        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil: E2E Uzmanlık 2" }).ClickAsync();
        await oturum.OnaylaAsync();
        await oturum.BasariBeklerAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Veteriner_ekle_fotograf_musaitlik_sil()
    {
        await using var oturum = await Yonetici();
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/AdminVeterinarians/Create");
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("zorunlu");
        await sayfa.FillAsync("#Ad", "Silinecek");
        await sayfa.FillAsync("#Soyad", "Hekim");
        await sayfa.FillAsync("#Eposta", "sil.vet@example.test");
        await sayfa.FillAsync("#TelefonNumarasi", "05551112244");
        await sayfa.FillAsync("#Sifre", UygulamaSabitesi.Sifre);
        await sayfa.FillAsync("#SifreTekrari", UygulamaSabitesi.Sifre);
        await sayfa.SetInputFilesAsync("#Fotograf", new FilePayload { Name = "not.txt", MimeType = "text/plain", Buffer = [1, 2, 3] });
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("JPG, PNG veya WEBP");
        await sayfa.SetInputFilesAsync("#Fotograf", Path.Combine(UygulamaSabitesi.KokDizin, "wwwroot", "img", "vets", "vet-2.jpg"));
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        await oturum.GorselleriKontrolEtAsync();

        await oturum.GitAsync("/AdminVeterinarians?q=Silinecek");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle: Silinecek Hekim" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Veterinerler");
        await oturum.GorselleriKontrolEtAsync();
        await sayfa.CheckAsync("#FotografiKaldir");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();

        await oturum.GitAsync("/AdminVeterinarians?q=Silinecek");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Müsaitlik: Silinecek Hekim" }).ClickAsync();
        await oturum.YoneticiDuzeniniBeklerAsync("Veterinerler");
        await sayfa.SelectOptionAsync("#Form_Gun", "Monday");
        await sayfa.FillAsync("#Form_BaslangicZamani", "12:00");
        await sayfa.FillAsync("#Form_BitisZamani", "10:00");
        await sayfa.ClickAsync("main button:has-text('Ekle')");
        await oturum.HataBeklerAsync("Bitiş saati başlangıç saatinden sonra");
        await sayfa.FillAsync("#Form_BitisZamani", "15:00");
        await sayfa.PressAsync("#Form_BitisZamani", "Tab");
        await sayfa.ClickAsync("main button:has-text('Ekle')");
        await oturum.BasariBeklerAsync();
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle" }).ClickAsync();
        await sayfa.FillAsync("#Form_BitisZamani", "14:00");
        await sayfa.ClickAsync("main button:has-text('Güncelle')");
        await oturum.BasariBeklerAsync();
        await oturum.EkranGoruntusuAlAsync("desktop-admin-availability");
        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil" }).ClickAsync();
        await oturum.OnaylaAsync();
        await oturum.BasariBeklerAsync();
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Veterinerler" }).Last.ClickAsync();

        await oturum.GitAsync("/AdminVeterinarians?q=Silinecek");
        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil: Silinecek Hekim" }).ClickAsync();
        await oturum.OnaylaAsync();
        await oturum.BasariBeklerAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Klinik_ayarlari_dogrula_ve_kaydet()
    {
        await using var oturum = await Yonetici();
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/AdminClinic");
        var orijinal = await sayfa.InputValueAsync("#Telefon");
        await sayfa.FillAsync("#Telefon", "abc");
        await sayfa.ClickAsync("main button[type=submit]");
        await Expect(sayfa.Locator("span[data-valmsg-for=Telefon]")).Not.ToBeEmptyAsync();
        await sayfa.FillAsync("#Telefon", "0264 111 22 33");
        await sayfa.FillAsync("#Gunler_1__KapanisSaati", "08:00");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.HataBeklerAsync("Kapanış saati açılıştan sonra olmalıdır.");
        await sayfa.FillAsync("#Gunler_1__KapanisSaati", "19:00");
        // Kapalı gün işaretlenince saatler devre dışı kalır.
        await sayfa.CheckAsync("#Gunler_1__KapaliMi");
        await Expect(sayfa.Locator("#Gunler_1__AcilisSaati")).ToBeDisabledAsync();
        await sayfa.UncheckAsync("#Gunler_1__KapaliMi");
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.BasariBeklerAsync();
        await oturum.GitAsync("/");
        await oturum.HataBeklerAsync("Hizmetlerimiz");
        await Expect(sayfa.Locator("footer")).ToContainTextAsync("0264 111 22 33");
        await oturum.GitAsync("/AdminClinic");
        await sayfa.FillAsync("#Telefon", orijinal);
        await sayfa.ClickAsync("main button[type=submit]");
        await oturum.BasariBeklerAsync();
        oturum.SaglikliOldugunuDogrula();
    }
}
