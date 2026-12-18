using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HasreVet.E2E;

// Hasre AI arayüzü ve gerçek uygulama içinden MCP çağrısı. Model kapalıyken de açık istekler çalışır.
[Collection("app")]
public sealed class AsistanTestleri(UygulamaSabitesi uygulama)
{
    [Fact]
    public async Task Uye_asistani_kullanir_digerleri_gormez()
    {
        await using (var yonetici = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.YoneticiEposta))
            await Expect(yonetici.Sayfa.Locator("#hasreAi")).ToHaveCountAsync(0);
        await using (var veteriner = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.VeterinerEposta))
            await Expect(veteriner.Sayfa.Locator("#hasreAi")).ToHaveCountAsync(0);

        await using var oturum = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.UyeEposta);
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/Member/Create");
        await sayfa.FillAsync("#Ad", "Zeytin");
        await sayfa.FillAsync("#Tur", "Kedi");
        await oturum.KaydetAsync();

        var mesajlar = sayfa.Locator("#aiMessages .ai-message");
        await Expect(sayfa.Locator("#aiWindow")).ToBeHiddenAsync();
        await sayfa.ClickAsync("#aiToggle");
        await Expect(mesajlar.First).ToHaveTextAsync("Merhaba Üye! Ben Hasre AI. Minik dostunuz için bugün size nasıl yardımcı olabilirim?");
        await sayfa.ClickAsync("[data-action=pets]");
        await Expect(mesajlar.Last).ToContainTextAsync("Zeytin (Kedi)");
        await sayfa.ClickAsync("[data-action=services]");
        await Expect(mesajlar.Last).ToContainTextAsync("Genel Muayene");
        await oturum.EkranGoruntusuAlAsync("desktop-assistant");

        await sayfa.ClickAsync("#aiMinimize");
        await Expect(sayfa.Locator("#aiWindow")).ToBeHiddenAsync();
        await oturum.GitAsync("/Member");
        await sayfa.ClickAsync("#aiToggle");
        await Expect(mesajlar.Last).ToContainTextAsync("Genel Muayene"); // Geçmiş sayfa değişince korunur.
        await sayfa.ClickAsync("#aiClear");
        await Expect(mesajlar).ToHaveCountAsync(1);

        await sayfa.SetViewportSizeAsync(375, 812);
        var kutu = (await sayfa.Locator("#aiWindow").BoundingBoxAsync())!;
        Assert.True(kutu.X >= 0 && kutu.X + kutu.Width <= 375 && kutu.Y >= 0 && kutu.Y + kutu.Height <= 812);
        await sayfa.ScreenshotAsync(new() { Path = Path.Combine(UygulamaSabitesi.Ciktilar, "mobile-assistant.png") });
        await sayfa.SetViewportSizeAsync(1366, 850);

        await sayfa.FillAsync("#aiInput", "Merhaba");
        await sayfa.PressAsync("#aiInput", "Enter");
        await Expect(mesajlar.Last).ToContainTextAsync("yanıt veremiyor");
        await sayfa.ClickAsync("#aiClear");
        await Expect(mesajlar).ToHaveCountAsync(1);

        var tarih = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Europe/Istanbul")).AddDays(9);
        if (tarih.DayOfWeek == DayOfWeek.Sunday) tarih = tarih.AddDays(1);
        await sayfa.FillAsync("#aiInput", $"Zeytin için {tarih:yyyy-MM-dd} saat 11:00 genel muayene randevusu al");
        await sayfa.PressAsync("#aiInput", "Enter");
        var kart = sayfa.Locator(".ai-card");
        await Expect(kart).ToContainTextAsync("Zeytin");
        await Expect(kart).ToContainTextAsync("11:00");
        await oturum.EkranGoruntusuAlAsync("desktop-assistant-confirm");
        await kart.GetByRole(AriaRole.Button, new() { Name = "Randevuyu onayla" }).ClickAsync();
        await Expect(mesajlar.Last).ToContainTextAsync("Randevu talebiniz oluşturuldu", new() { Timeout = 30000 });
        await oturum.GitAsync("/Appointments");
        await Expect(sayfa.Locator("tbody tr", new() { HasTextString = "Zeytin" })).ToHaveCountAsync(1);
        oturum.SaglikliOldugunuDogrula();
    }
}
