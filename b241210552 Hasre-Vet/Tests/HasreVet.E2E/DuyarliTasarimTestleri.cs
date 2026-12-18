using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HasreVet.E2E;

// Masaüstü, tablet ve mobil: yatay taşma, açılır menüler ve ekran görüntüleri.
[Collection("app")]
public sealed class DuyarliTasarimTestleri(UygulamaSabitesi uygulama)
{
    [Theory]
    [InlineData("desktop", 1366, 850)]
    [InlineData("tablet", 768, 1024)]
    [InlineData("mobile", 375, 812)]
    public async Task Sayfalar_ekrana_sigar_ve_menuler_acilir(string boyut, int genislik, int yukseklik)
    {
        var tasma = new List<string>();
        foreach (var (rol, eposta, adresler) in new (string, string?, string[])[]
        {
            ("anon", null, ["/", "/Account/Login", "/Account/Register"]),
            ("member", UygulamaSabitesi.UyeEposta, ["/Member", "/Member/Create", "/Appointments", "/Appointments/Create", "/Account/Profile", "/Account/ChangePassword"]),
            ("vet", UygulamaSabitesi.VeterinerEposta, ["/Veterinarian", "/Appointments", "/Vaccinations", "/Account/Profile"]),
            ("admin", UygulamaSabitesi.YoneticiEposta, ["/Admin", "/Appointments", "/AdminServices", "/AdminServices/Create", "/AdminVeterinarians", "/AdminVeterinarians/Create", "/AdminSpecialties", "/AdminClinic", "/Vaccinations", "/Account/Profile"])
        })
        {
            await using var oturum = eposta is null
                ? await Oturum.AcAsync(uygulama, genislik, yukseklik)
                : await Oturum.GirisYapAsync(uygulama, eposta, genislik, yukseklik);
            foreach (var adres in adresler)
            {
                await oturum.GitAsync(adres);
                var ek = await oturum.Sayfa.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth");
                if (ek > 0) tasma.Add($"{boyut} {rol} {adres}: {ek}px");
                await oturum.EkranGoruntusuAlAsync($"{boyut}-{rol}{(adres == "/" ? "-home" : adres.Replace('/', '-'))}");
            }

            if (rol == "admin" && genislik < 992)
            {
                await oturum.GitAsync("/Appointments");
                await oturum.YoneticiDuzeniniBeklerAsync("Randevular");
                await oturum.Sayfa.ClickAsync(".admin-topbar button");
                await Expect(oturum.Sayfa.Locator("#adminMenu")).ToBeInViewportAsync();
                await oturum.Sayfa.ScreenshotAsync(new() { Path = Path.Combine(UygulamaSabitesi.Ciktilar, $"{boyut}-admin-menu-open.png") });
                await oturum.Sayfa.ClickAsync("#adminMenu .btn-close");
                await Expect(oturum.Sayfa.Locator("#adminMenu")).Not.ToBeInViewportAsync();
                await oturum.Sayfa.ClickAsync(".admin-topbar button");
                await oturum.Sayfa.Locator("#adminMenu").GetByRole(AriaRole.Link, new() { Name = "Hizmetler" }).ClickAsync();
                await oturum.Sayfa.WaitForURLAsync("**/AdminServices");
            }
            if (rol != "admin" && genislik < 1200)
            {
                await oturum.GitAsync(eposta is null ? "/" : adresler[0]);
                if (await oturum.Sayfa.Locator(".navbar-toggler").CountAsync() == 1)
                {
                    await oturum.Sayfa.ClickAsync(".navbar-toggler");
                    await Expect(oturum.Sayfa.Locator("#mainNav")).ToHaveClassAsync(new System.Text.RegularExpressions.Regex("show"));
                    await oturum.Sayfa.ScreenshotAsync(new() { Path = Path.Combine(UygulamaSabitesi.Ciktilar, $"{boyut}-{rol}-menu-open.png") });
                }
            }
            oturum.SaglikliOldugunuDogrula();
        }
        Assert.True(tasma.Count == 0, string.Join('\n', tasma));
    }
}
