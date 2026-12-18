using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Xunit;
using static Microsoft.Playwright.Assertions;

namespace HasreVet.E2E;

// Uçtan uca: hayvan kaydı, randevu, onay, muayene notu, aşı ve geçmiş; çakışma ve yetkisiz erişim.
[Collection("app")]
public sealed class KlinikAkisiTestleri(UygulamaSabitesi uygulama)
{
    // Pazar kapalı olduğu için sonraki açık gün seçilir.
    private static string Gun(int kaydirma)
    {
        var gun = DateTime.Today.AddDays(kaydirma);
        if (gun.DayOfWeek == DayOfWeek.Sunday) gun = gun.AddDays(1);
        return gun.ToString("yyyy-MM-dd");
    }

    private static async Task<int> HayvanEkleAsync(Oturum oturum, string ad)
    {
        await oturum.GitAsync("/Member/Create");
        await oturum.Sayfa.FillAsync("#Ad", ad);
        await oturum.Sayfa.FillAsync("#Tur", "Kedi");
        await oturum.Sayfa.FillAsync("#Irk", "Tekir");
        await oturum.Sayfa.FillAsync("#DogumTarihi", "2022-05-01");
        await oturum.Sayfa.FillAsync("#Agirlik", "4.25");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        var baglantiAdresi = await oturum.Sayfa.GetByRole(AriaRole.Link, new() { Name = "Detay: " + ad }).GetAttributeAsync("href");
        return int.Parse(baglantiAdresi!.Split('/')[^1]);
    }

    private static async Task<string> RandevuFormunuDoldurAsync(Oturum oturum, string hayvanAdi, string tarih, string? saat = null)
    {
        var sayfa = oturum.Sayfa;
        await sayfa.SelectOptionAsync("#EvcilHayvanId", new SelectOptionValue { Label = hayvanAdi });
        var hizmet = await sayfa.Locator("#KlinikHizmetiId option", new() { HasTextString = "Genel Muayene" })
            .GetAttributeAsync("value");
        await sayfa.SelectOptionAsync("#KlinikHizmetiId", hizmet!);
        await Expect(sayfa.Locator("#VeterinerId option", new() { HasTextString = UygulamaSabitesi.VeterinerAdi })).ToHaveCountAsync(1);
        await sayfa.SelectOptionAsync("#VeterinerId", new SelectOptionValue { Label = UygulamaSabitesi.VeterinerAdi });
        await sayfa.FillAsync("#Tarih", tarih);
        await Expect(sayfa.Locator("#Saat option").Nth(1)).ToBeAttachedAsync();
        saat ??= await sayfa.Locator("#Saat option").Nth(1).GetAttributeAsync("value");
        await sayfa.SelectOptionAsync("#Saat", saat!);
        return saat!;
    }

    private static int AdresindenIdAl(IPage sayfa) => int.Parse(Regex.Match(sayfa.Url, @"/Details/(\d+)").Groups[1].Value);

    [Fact]
    public async Task Hayvan_crud_ve_dogrulama()
    {
        await using var oturum = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.UyeEposta);
        var sayfa = oturum.Sayfa;
        await oturum.GitAsync("/Member");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Yeni Hayvan" }).ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Panelim");
        await oturum.KaydetAsync();
        await oturum.HataBeklerAsync("İsim zorunludur.");
        await sayfa.FillAsync("#Ad", "   ");
        await sayfa.FillAsync("#Tur", "Kedi");
        await sayfa.FillAsync("#DogumTarihi", DateTime.Today.AddDays(5).ToString("yyyy-MM-dd"));
        await sayfa.FillAsync("#Agirlik", "-3");
        await oturum.IstemciDogrulamasizGonderAsync("main form");
        await oturum.HataBeklerAsync("İsim zorunludur.");
        await oturum.HataBeklerAsync("Kilo 0,01 ile 1000");

        await HayvanEkleAsync(oturum, "Silinecek Pati");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle: Silinecek Pati" }).ClickAsync();
        // Düzenleme ekranı kayıtlı kiloyu ve doğum tarihini kaybetmemeli.
        await Expect(sayfa.Locator("#Agirlik")).ToHaveValueAsync("4.25");
        await Expect(sayfa.Locator("#DogumTarihi")).ToHaveValueAsync("2022-05-01");
        await sayfa.FillAsync("#Agirlik", "5.5");
        await oturum.KaydetAsync();
        await oturum.BasariBeklerAsync();
        await oturum.HataBeklerAsync("5,5 kg");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Detay: Silinecek Pati" }).ClickAsync();
        await oturum.SiteDuzeniniBeklerAsync("Panelim");
        await oturum.HataBeklerAsync("Aşı kaydı bulunmuyor.");
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Listeye Dön" }).ClickAsync();
        await sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil: Silinecek Pati" }).ClickAsync();
        await oturum.OnaylaAsync();
        await oturum.BasariBeklerAsync();
        oturum.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Tam_klinik_akisi()
    {
        await using var uye = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.UyeEposta);
        await using var diger = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.DigerUyeEposta);
        await using var veteriner = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.VeterinerEposta);
        await using var yonetici = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.YoneticiEposta);
        var evcilHayvanId = await HayvanEkleAsync(uye, "Akış Pamuk");
        await HayvanEkleAsync(diger, "Akış Boncuk");

        // Randevu oluşturma
        var m = uye.Sayfa;
        await uye.GitAsync("/Member");
        await m.GetByRole(AriaRole.Link, new() { Name = "Randevu Al" }).Last.ClickAsync();
        await m.ClickAsync("main button[type=submit]");
        await uye.HataBeklerAsync("Evcil hayvan seçiniz.");
        var tarih = Gun(2);
        var saat = await RandevuFormunuDoldurAsync(uye, "Akış Pamuk", tarih);
        await uye.EkranGoruntusuAlAsync("desktop-member-appointment-form");
        await uye.KaydetAsync();
        await uye.BasariBeklerAsync();
        await uye.SiteDuzeniniBeklerAsync("Panelim");
        var id = AdresindenIdAl(m);
        await uye.HataBeklerAsync("Akış Pamuk");

        // Düzenleme: mevcut seçimler korunmalı
        await m.GetByRole(AriaRole.Link, new() { Name = "Düzenle" }).ClickAsync();
        await Expect(m.Locator("#Saat")).ToHaveValueAsync(saat);
        await Expect(m.Locator("#Tarih")).ToHaveValueAsync(tarih);
        await uye.KaydetAsync();
        await uye.BasariBeklerAsync();

        // Çakışma: dolu saat listede olmamalı; zorla gönderilirse sunucu reddetmeli.
        await diger.GitAsync("/Appointments/Create");
        await RandevuFormunuDoldurAsync(diger, "Akış Boncuk", tarih);
        await Expect(diger.Sayfa.Locator($"#Saat option[value='{saat}']")).ToHaveCountAsync(0);
        await diger.Sayfa.EvalOnSelectorAsync("#Saat", "(s, t) => { s.add(new Option(t, t)); s.value = t; }", saat);
        await diger.KaydetAsync();
        await diger.HataBeklerAsync("başka bir randevu var");
        await diger.EkranGoruntusuAlAsync("desktop-member-conflict");

        // Geçmiş tarih
        await diger.Sayfa.FillAsync("#Tarih", DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"));
        await diger.Sayfa.ClickAsync("main button[type=submit]");
        await diger.HataBeklerAsync("Geçmiş bir zamana randevu alınamaz.");

        // Başka üyenin kaydına erişim
        await diger.GitAsync($"/Appointments/Details/{id}", 404);
        await diger.GitAsync($"/Appointments/Edit/{id}", 404);
        await diger.GitAsync($"/Member/Details/{evcilHayvanId}", 404);
        await diger.GitAsync($"/Member/Edit/{evcilHayvanId}", 404);
        await diger.Sayfa.WaitForLoadStateAsync();

        // Admin randevu ekranları (sidebar kaybolmamalı)
        await yonetici.GitAsync("/Appointments");
        await yonetici.YoneticiDuzeniniBeklerAsync("Randevular");
        await yonetici.EkranGoruntusuAlAsync("desktop-admin-appointments-filled");
        await yonetici.Sayfa.Locator("tr", new() { HasTextString = "Akış Pamuk" }).GetByRole(AriaRole.Link, new() { Name = "Detay" }).ClickAsync();
        await yonetici.YoneticiDuzeniniBeklerAsync("Randevular");
        await yonetici.EkranGoruntusuAlAsync("desktop-admin-appointment-details");
        await yonetici.Sayfa.GetByRole(AriaRole.Link, new() { Name = "Düzenle" }).ClickAsync();
        await yonetici.YoneticiDuzeniniBeklerAsync("Randevular");
        await yonetici.Sayfa.GetByRole(AriaRole.Link, new() { Name = "Vazgeç" }).ClickAsync();

        // Veteriner onayı
        var v = veteriner.Sayfa;
        await veteriner.GitAsync($"/Veterinarian?date={tarih}");
        await veteriner.SiteDuzeniniBeklerAsync("Panelim");
        await veteriner.EkranGoruntusuAlAsync("desktop-vet-calendar");
        var satir = v.Locator("tr", new() { HasTextString = "Akış Pamuk" });
        await satir.GetByRole(AriaRole.Button, new() { Name = "Onayla" }).ClickAsync();
        await veteriner.BasariBeklerAsync();
        await veteriner.HataBeklerAsync("Onaylandı");
        await uye.GitAsync($"/Appointments/Details/{id}");
        await uye.HataBeklerAsync("Onaylandı");

        // Randevu zamanı geçince tamamlama ve muayene notu
        uygulama.RandevuyuGecmiseTasi(id);
        await veteriner.GitAsync($"/Appointments/Details/{id}");
        await v.GetByRole(AriaRole.Button, new() { Name = "Tamamlandı Olarak İşaretle" }).ClickAsync();
        await veteriner.BasariBeklerAsync();
        await v.GetByRole(AriaRole.Link, new() { Name = "Muayene Notu Ekle" }).ClickAsync();
        await veteriner.KaydetAsync();
        await veteriner.HataBeklerAsync("Muayene notu zorunludur.");
        await v.FillAsync("#NotMetni", "Genel durum iyi.\nKontrol önerildi.");
        await veteriner.KaydetAsync();
        await veteriner.BasariBeklerAsync();
        await v.GetByRole(AriaRole.Link, new() { Name = "Muayene Notu Düzenle" }).ClickAsync();
        await v.FillAsync("#NotMetni", "Genel durum iyi. Güncellendi.");
        await veteriner.KaydetAsync();
        await veteriner.BasariBeklerAsync();
        await veteriner.GitAsync($"/Veterinarian?date={DateTime.Today.AddDays(-2):yyyy-MM-dd}");
        await v.Locator("tr", new() { HasTextString = "Akış Pamuk" }).GetByRole(AriaRole.Link, new() { Name = "Muayene Notu" }).ClickAsync();
        await Expect(v.Locator("#NotMetni")).ToHaveValueAsync("Genel durum iyi. Güncellendi.");

        // Aşı kaydı: oluştur, doğrula, düzenle, sil, yeniden ekle
        await veteriner.GitAsync("/Veterinarian");
        await v.GetByRole(AriaRole.Link, new() { Name = "Hastalar ve Aşılar" }).ClickAsync();
        await veteriner.SiteDuzeniniBeklerAsync("Panelim");
        await v.Locator("tr", new() { HasTextString = "Akış Pamuk" }).GetByRole(AriaRole.Link, new() { Name = "Hasta Detayı" }).ClickAsync();
        await v.GetByRole(AriaRole.Link, new() { Name = "Yeni Aşı" }).ClickAsync();
        await veteriner.KaydetAsync();
        await veteriner.HataBeklerAsync("Aşı adı zorunludur.");
        await v.FillAsync("#AsiAdi", "Kuduz");
        await v.FillAsync("#SonrakiDozTarihi", DateTime.Today.AddDays(-5).ToString("yyyy-MM-dd"));
        await veteriner.KaydetAsync();
        await veteriner.HataBeklerAsync("Sonraki doz tarihi uygulama tarihinden sonra olmalıdır.");
        await v.FillAsync("#SonrakiDozTarihi", DateTime.Today.AddDays(365).ToString("yyyy-MM-dd"));
        await veteriner.KaydetAsync();
        await veteriner.BasariBeklerAsync();
        await v.GetByRole(AriaRole.Link, new() { Name = "Düzenle: Kuduz" }).ClickAsync();
        await Expect(v.Locator("#UygulamaTarihi")).ToHaveValueAsync(DateTime.Today.ToString("yyyy-MM-dd"));
        await v.FillAsync("#AsiAdi", "Kuduz Aşısı");
        await veteriner.KaydetAsync();
        await veteriner.BasariBeklerAsync();
        await v.GetByRole(AriaRole.Button, new() { Name = "Sil: Kuduz Aşısı" }).ClickAsync();
        await veteriner.OnaylaAsync();
        await veteriner.BasariBeklerAsync();
        await v.GetByRole(AriaRole.Link, new() { Name = "Yeni Aşı" }).ClickAsync();
        await v.FillAsync("#AsiAdi", "Karma Aşı");
        await v.FillAsync("#SonrakiDozTarihi", DateTime.Today.AddDays(30).ToString("yyyy-MM-dd"));
        await veteriner.KaydetAsync();
        await veteriner.EkranGoruntusuAlAsync("desktop-vet-patient");

        // Üye geçmişi görür
        await uye.GitAsync($"/Member/Details/{evcilHayvanId}");
        await uye.HataBeklerAsync("Karma Aşı");
        await uye.HataBeklerAsync("Güncellendi.");
        await uye.EkranGoruntusuAlAsync("desktop-member-history");
        await m.GetByRole(AriaRole.Link, new() { Name = "Randevu detayı" }).ClickAsync();
        await uye.HataBeklerAsync("Tamamlandı");
        await uye.GitAsync("/Member");
        await m.GetByRole(AriaRole.Button, new() { Name = "Sil: Akış Pamuk" }).ClickAsync();
        await uye.OnaylaAsync();
        await uye.HataBeklerAsync("silinemez");

        // Admin: hasta detayında sidebar
        await yonetici.GitAsync($"/Vaccinations/Details/{evcilHayvanId}");
        await yonetici.YoneticiDuzeniniBeklerAsync("Aşı Yönetimi");
        await yonetici.EkranGoruntusuAlAsync("desktop-admin-patient");
        await yonetici.GitAsync("/Admin");
        await yonetici.HataBeklerAsync("Akış Pamuk");
        await yonetici.EkranGoruntusuAlAsync("desktop-admin-dashboard-filled");

        // İptal (üye), reddet (veteriner), sil (admin)
        await uye.GitAsync("/Appointments/Create");
        await RandevuFormunuDoldurAsync(uye, "Akış Pamuk", Gun(4));
        await uye.KaydetAsync();
        var iptalId = AdresindenIdAl(m);
        await m.GetByRole(AriaRole.Button, new() { Name = "İptal Et" }).ClickAsync();
        // Onay penceresi iptal işlemini "silme" diye adlandırmamalı.
        await Expect(m.Locator("#confirmModal")).Not.ToContainTextAsync(new Regex("sil", RegexOptions.IgnoreCase));
        await uye.OnaylaAsync();
        await uye.HataBeklerAsync("İptal Edildi");

        await uye.GitAsync("/Appointments/Create");
        await RandevuFormunuDoldurAsync(uye, "Akış Pamuk", Gun(5));
        await uye.KaydetAsync();
        var reddedilenId = AdresindenIdAl(m);
        await veteriner.GitAsync($"/Appointments/Details/{reddedilenId}");
        await v.GetByRole(AriaRole.Button, new() { Name = "Reddet" }).ClickAsync();
        await Expect(v.Locator("#confirmModal")).Not.ToContainTextAsync(new Regex("sil", RegexOptions.IgnoreCase));
        await veteriner.OnaylaAsync();
        await veteriner.HataBeklerAsync("Reddedildi");

        foreach (var hedefDurum in new[] { iptalId, reddedilenId })
        {
            await yonetici.GitAsync($"/Appointments/Details/{hedefDurum}");
            await yonetici.Sayfa.GetByRole(AriaRole.Button, new() { Name = "Sil" }).ClickAsync();
            await yonetici.OnaylaAsync();
            await yonetici.BasariBeklerAsync();
            await yonetici.YoneticiDuzeniniBeklerAsync("Randevular");
        }

        uye.SaglikliOldugunuDogrula();
        diger.SaglikliOldugunuDogrula();
        veteriner.SaglikliOldugunuDogrula();
        yonetici.SaglikliOldugunuDogrula();
    }

    [Fact]
    public async Task Yetkisiz_erisim_engellenir()
    {
        await using var anonim = await Oturum.AcAsync(uygulama);
        foreach (var adres in new[] { "/Admin", "/AdminServices", "/AdminClinic", "/Member", "/Veterinarian",
            "/Appointments", "/Vaccinations", "/Account/Profile" })
        {
            await anonim.GitAsync(adres);
            Assert.Contains("/Account/Login", anonim.Sayfa.Url);
        }

        foreach (var (eposta, yasak) in new[]
        {
            (UygulamaSabitesi.UyeEposta, new[] { "/Admin", "/AdminServices", "/AdminVeterinarians", "/AdminSpecialties", "/AdminClinic", "/Veterinarian", "/Vaccinations" }),
            (UygulamaSabitesi.VeterinerEposta, new[] { "/Admin", "/AdminServices", "/AdminClinic", "/Member", "/Appointments/Create" }),
            (UygulamaSabitesi.YoneticiEposta, new[] { "/Member", "/Veterinarian", "/Appointments/Note/1" })
        })
        {
            await using var oturum = await Oturum.GirisYapAsync(uygulama, eposta);
            foreach (var adres in yasak)
            {
                await oturum.GitAsync(adres, 403);
                await oturum.HataBeklerAsync("Erişim Engellendi");
            }
            await oturum.EkranGoruntusuAlAsync($"desktop-denied-{eposta.Split('@')[0]}");
            oturum.SaglikliOldugunuDogrula();
        }

        // Olmayan sayfa ve kayıtlar anlaşılır bir 404 sayfası göstermeli.
        await using var yonetici = await Oturum.GirisYapAsync(uygulama, UygulamaSabitesi.YoneticiEposta);
        foreach (var adres in new[] { "/yok-boyle-sayfa", "/Appointments/Details/999999", "/AdminServices/Edit/999999" })
        {
            await yonetici.GitAsync(adres, 404);
            await Expect(yonetici.Sayfa.Locator("main")).ToContainTextAsync("Sayfa bulunamadı");
        }
        await yonetici.EkranGoruntusuAlAsync("desktop-not-found");

        // Antiforgery token olmadan POST reddedilir.
        var gonderim = await yonetici.Sayfa.APIRequest.PostAsync("/AdminServices/Delete/1");
        Assert.Equal(400, gonderim.Status);
        Assert.Equal(401, (await anonim.Sayfa.APIRequest.GetAsync("/api/admin/service-stats")).Status);
        anonim.SaglikliOldugunuDogrula();
        yonetici.SaglikliOldugunuDogrula();
    }
}
