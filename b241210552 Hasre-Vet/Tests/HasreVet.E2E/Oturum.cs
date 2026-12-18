using Microsoft.Playwright;
using Xunit;

namespace HasreVet.E2E;

// Tek kullanıcılık tarayıcı oturumu. Console hataları, 4xx/5xx yanıtlar ve bozuk görseller toplanır.
public sealed class Oturum : IAsyncDisposable
{
    private readonly IBrowserContext veriBaglami;
    private readonly List<string> sorunlar = [];
    private int beklenenDurumKodlari;

    public IPage Sayfa { get; }

    private Oturum(IBrowserContext context, IPage sayfa)
    {
        this.veriBaglami = context;
        Sayfa = sayfa;
        sayfa.SetDefaultTimeout(10000);
        sayfa.Console += (_, mesaj) =>
        {
            if (mesaj.Type != "error") return;
            if (beklenenDurumKodlari != 0 && mesaj.Text.Contains($"status of {beklenenDurumKodlari}")) return;
            sorunlar.Add($"console: {mesaj.Text} @ {sayfa.Url}");
        };
        sayfa.PageError += (_, hata) => sorunlar.Add($"js: {hata} @ {sayfa.Url}");
        sayfa.Response += (_, yanit) =>
        {
            if (yanit.Status >= 400 && yanit.Status != beklenenDurumKodlari)
                sorunlar.Add($"HTTP {yanit.Status}: {yanit.Url}");
        };
        sayfa.RequestFailed += (_, istek) =>
        {
            // Sayfa değişirken iptal edilen istekler hata sayılmaz.
            if (istek.Failure != "net::ERR_ABORTED") sorunlar.Add($"istek başarısız: {istek.Url} {istek.Failure}");
        };
    }

    public static async Task<Oturum> AcAsync(UygulamaSabitesi uygulama, int genislik = 1366, int yukseklik = 850)
    {
        var context = await uygulama.Tarayici.NewContextAsync(new()
        {
            BaseURL = uygulama.TemelAdres, Locale = "tr-TR", ViewportSize = new() { Width = genislik, Height = yukseklik }
        });
        return new Oturum(context, await context.NewPageAsync());
    }

    public static async Task<Oturum> GirisYapAsync(UygulamaSabitesi uygulama, string eposta, int genislik = 1366, int yukseklik = 850)
    {
        var oturum = await AcAsync(uygulama, genislik, yukseklik);
        await oturum.GitAsync("/Account/Login");
        await oturum.Sayfa.FillAsync("#Eposta", eposta);
        await oturum.Sayfa.FillAsync("#Sifre", UygulamaSabitesi.Sifre);
        await oturum.Sayfa.ClickAsync("main button[type=submit]");
        await oturum.Sayfa.WaitForURLAsync(adres => !adres.Contains("/Account/Login"));
        return oturum;
    }

    public async Task KayitOlAsync(string eposta, string birinci, string son)
    {
        await GitAsync("/Account/Register");
        await Sayfa.FillAsync("#Ad", birinci);
        await Sayfa.FillAsync("#Soyad", son);
        await Sayfa.FillAsync("#TelefonNumarasi", "05554443322");
        await Sayfa.FillAsync("#Eposta", eposta);
        await Sayfa.FillAsync("#Sifre", UygulamaSabitesi.Sifre);
        await Sayfa.FillAsync("#SifreTekrari", UygulamaSabitesi.Sifre);
        await Sayfa.ClickAsync("main button[type=submit]");
        await Sayfa.WaitForURLAsync("**/Member");
    }

    // status: beklenen hata kodu (ör. yetkisiz erişimde 403/404). 0 ise sayfa başarılı olmalıdır.
    public async Task GitAsync(string adres, int durum = 0)
    {
        beklenenDurumKodlari = durum;
        var yanit = await Sayfa.GotoAsync(adres);
        await Sayfa.WaitForLoadStateAsync(LoadState.Load);
        if (yanit is not null)
        {
            if (durum == 0) Assert.True(yanit.Status < 400, $"{adres} -> {yanit.Status}");
            else Assert.Equal(durum, yanit.Status);
        }
        await GorselleriKontrolEtAsync();
    }

    public async Task GorselleriKontrolEtAsync()
    {
        var bozuk = await Sayfa.EvaluateAsync<string[]>(@"async () => {
            const images = [...document.images];
            images.forEach(i => i.loading = 'eager');
            await Promise.all(images.map(i => i.decode().catch(() => {})));
            return images.filter(i => !i.complete || i.naturalWidth === 0).map(i => i.src);
        }");
        foreach (var kaynak in bozuk) sorunlar.Add($"bozuk görsel: {kaynak} @ {Sayfa.Url}");
    }

    // Formun ana gönder düğmesi (çıkış düğmesi main dışında kalır).
    public async Task KaydetAsync()
    {
        // Alandan çıkınca doğrulama metni yenilenir ve düğme yer değiştirebilir; önce odak bırakılır.
        await Sayfa.EvaluateAsync("() => document.activeElement?.blur()");
        await Sayfa.ClickAsync("main button[type=submit]:has-text('Kaydet')");
        await Sayfa.WaitForLoadStateAsync();
    }

    // İstemci doğrulamasını atlayarak sunucu kurallarını sınar.
    public async Task IstemciDogrulamasizGonderAsync(string formSecicisi)
    {
        await Sayfa.RunAndWaitForResponseAsync(
            () => Sayfa.EvalOnSelectorAsync(formSecicisi, "form => HTMLFormElement.prototype.submit.call(form)"),
            r => r.Request.Method == "POST");
        await Sayfa.WaitForLoadStateAsync();
    }

    public async Task OnaylaAsync()
    {
        await Sayfa.ClickAsync("#confirmOk");
        await Sayfa.WaitForLoadStateAsync();
    }

    public Task BasariBeklerAsync() => Assertions.Expect(Sayfa.Locator("main .alert-success")).ToBeVisibleAsync();

    public Task HataBeklerAsync(string metin) => Assertions.Expect(Sayfa.Locator("main")).ToContainTextAsync(metin);

    // Yönetim şablonu: sidebar var, üst menü yok, doğru menü aktif.
    public async Task YoneticiDuzeniniBeklerAsync(string? aktifMenu)
    {
        await Assertions.Expect(Sayfa.Locator("#adminMenu")).ToHaveCountAsync(1);
        await Assertions.Expect(Sayfa.Locator(".app-navbar")).ToHaveCountAsync(0);
        var genislik = Sayfa.ViewportSize!.Width;
        if (genislik >= 992) await Assertions.Expect(Sayfa.Locator("#adminMenu")).ToBeVisibleAsync();
        else await Assertions.Expect(Sayfa.Locator(".admin-topbar button")).ToBeVisibleAsync();
        var aktif = Sayfa.Locator("#adminMenu a.active");
        if (aktifMenu is null) await Assertions.Expect(aktif).ToHaveCountAsync(0);
        else
        {
            await Assertions.Expect(aktif).ToHaveCountAsync(1);
            await Assertions.Expect(aktif).ToHaveTextAsync(aktifMenu);
        }
    }

    // Site şablonu: üst menü var, sidebar yok, doğru bağlantı aktif.
    public async Task SiteDuzeniniBeklerAsync(string? aktifMenu)
    {
        await Assertions.Expect(Sayfa.Locator(".app-navbar")).ToHaveCountAsync(1);
        await Assertions.Expect(Sayfa.Locator("#adminMenu")).ToHaveCountAsync(0);
        var aktif = Sayfa.Locator(".app-navbar .nav-link.active");
        if (aktifMenu is null) await Assertions.Expect(aktif).ToHaveCountAsync(0);
        else
        {
            await Assertions.Expect(aktif).ToHaveCountAsync(1);
            await Assertions.Expect(aktif).ToHaveTextAsync(aktifMenu);
        }
    }

    public async Task EkranGoruntusuAlAsync(string ad)
    {
        await Sayfa.EvaluateAsync("() => document.fonts.ready");
        await Sayfa.ScreenshotAsync(new() { Path = Path.Combine(UygulamaSabitesi.Ciktilar, ad + ".png"), FullPage = true });
    }

    public void SaglikliOldugunuDogrula() => Assert.True(sorunlar.Count == 0, string.Join('\n', sorunlar.Distinct()));

    public async ValueTask DisposeAsync() => await veriBaglami.DisposeAsync();
}
