using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Microsoft.Data.Sqlite;
using Microsoft.Playwright;
using Xunit;

namespace HasreVet.E2E;

// Uygulamayı geçici bir klasöre yayımlar ve geçici bir SQLite veritabanıyla başlatır.
// Projedeki app.db ve wwwroot hiç kullanılmaz. E2E_HEADLESS=1 verilmezse tarayıcı görünür açılır.
public sealed class UygulamaSabitesi : IAsyncLifetime
{
    public const string YoneticiEposta = "b241210552@sakarya.edu.tr";
    public const string Sifre = "Test-Only-493!";
    public const string VeterinerEposta = "vet.e2e@example.test";
    public const string UyeEposta = "uye.e2e@example.test";
    public const string DigerUyeEposta = "uye2.e2e@example.test";
    public const string VeterinerAdi = "Deniz Hekim";

    public static readonly string KokDizin = KokuBul();
    public static readonly string Ciktilar = Path.Combine(KokDizin, "Tests", "HasreVet.E2E", "artifacts");

    private readonly string calismaDizini = Path.Combine(Path.GetTempPath(), "hasrevet-e2e-" + Guid.NewGuid().ToString("N"));
    private Process? uygulama;
    private IPlaywright? playwright;
    private readonly List<string> gunluk = [];

    public string TemelAdres { get; private set; } = "";
    public IBrowser Tarayici { get; private set; } = null!;
    public string VeritabaniYolu => Path.Combine(calismaDizini, "e2e.db");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Ciktilar);
        var site = Path.Combine(calismaDizini, "site");
        await CalistirAsync("dotnet", $"publish \"{Path.Combine(KokDizin, "HasreVet.csproj")}\" -c Release -o \"{site}\" --nologo", KokDizin);

        var kapi = BosPortBul();
        TemelAdres = $"http://127.0.0.1:{kapi}";
        var baslangic = new ProcessStartInfo("dotnet", $"HasreVet.dll --urls {TemelAdres}")
        {
            WorkingDirectory = site, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        };
        // Ortam değişkenleri user-secrets ve appsettings değerlerinin üzerine yazar.
        baslangic.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        baslangic.Environment["ConnectionStrings__DefaultConnection"] = $"DataSource={VeritabaniYolu}";
        baslangic.Environment["Assistant__OllamaUrl"] = "http://127.0.0.1:1/api/chat"; // Model çevrimdışı.
        baslangic.Environment["Seed__AdminPassword"] = Sifre;
        baslangic.Environment["Seed__StudentNumber"] = YoneticiEposta.Split('@')[0];
        uygulama = Process.Start(baslangic)!;
        uygulama.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (gunluk) gunluk.Add(e.Data); };
        uygulama.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (gunluk) gunluk.Add(e.Data); };
        uygulama.BeginOutputReadLine();
        uygulama.BeginErrorReadLine();

        using var httpIstemcisi = new HttpClient();
        for (var i = 0; ; i++)
        {
            try { if ((await httpIstemcisi.GetAsync(TemelAdres)).IsSuccessStatusCode) break; }
            catch (HttpRequestException) { }
            if (i > 120 || uygulama.HasExited) throw new InvalidOperationException("Uygulama başlamadı:\n" + SunucuGunlugu());
            await Task.Delay(500);
        }

        playwright = await Playwright.CreateAsync();
        var arayuzsuz = Environment.GetEnvironmentVariable("E2E_HEADLESS") == "1";
        Tarayici = await playwright.Chromium.LaunchAsync(new() { Headless = arayuzsuz, SlowMo = arayuzsuz ? 0 : 40 });

        await HesaplariOlusturAsync();
    }

    public async Task DisposeAsync()
    {
        if (Tarayici is not null) await Tarayici.CloseAsync();
        playwright?.Dispose();
        File.WriteAllText(Path.Combine(Ciktilar, "server.log"), SunucuGunlugu());
        if (uygulama is { HasExited: false }) { uygulama.Kill(true); await uygulama.WaitForExitAsync(); }
        SqliteConnection.ClearAllPools();
        try { Directory.Delete(calismaDizini, true); } catch (IOException) { }
    }

    public string SunucuGunlugu() { lock (gunluk) return string.Join('\n', gunluk); }

    // Test hesapları gerçek arayüzden oluşturulur: üyeler kayıt formundan, veteriner admin panelinden.
    private async Task HesaplariOlusturAsync()
    {
        foreach (var (eposta, birinci) in new[] { (UyeEposta, "Üye"), (DigerUyeEposta, "Diğer") })
        {
            await using var oturum = await Oturum.AcAsync(this);
            await oturum.KayitOlAsync(eposta, birinci, "Kullanıcı");
            oturum.SaglikliOldugunuDogrula();
        }

        await using var yonetici = await Oturum.GirisYapAsync(this, YoneticiEposta);
        var sayfa = yonetici.Sayfa;
        await yonetici.GitAsync("/AdminVeterinarians/Create");
        await sayfa.FillAsync("#Ad", VeterinerAdi.Split(' ')[0]);
        await sayfa.FillAsync("#Soyad", VeterinerAdi.Split(' ')[1]);
        await sayfa.FillAsync("#Eposta", VeterinerEposta);
        await sayfa.FillAsync("#TelefonNumarasi", "05551112233");
        await sayfa.FillAsync("#Sifre", Sifre);
        await sayfa.FillAsync("#SifreTekrari", Sifre);
        foreach (var kutu in await sayfa.Locator("input[name=HizmetIdleri]").AllAsync()) await kutu.CheckAsync();
        await sayfa.Locator("input[name=UzmanlikIdleri]").First.CheckAsync();
        await yonetici.KaydetAsync();
        await yonetici.BasariBeklerAsync();

        // Pazar hariç her gün 09:00-16:00 müsaitlik.
        await sayfa.GetByRole(AriaRole.Link, new() { Name = "Müsaitlik: " + VeterinerAdi }).ClickAsync();
        foreach (var gun in new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" })
        {
            await sayfa.SelectOptionAsync("#Form_Gun", gun);
            await sayfa.FillAsync("#Form_BaslangicZamani", "09:00");
            await sayfa.FillAsync("#Form_BitisZamani", "16:00");
            await sayfa.ClickAsync("main button:has-text('Ekle')");
            await yonetici.BasariBeklerAsync();
        }
        yonetici.SaglikliOldugunuDogrula();
    }

    // Tamamlama ve muayene notu için randevunun geçmişte kalması gerekir: yalnızca geçici DB'de zaman geri alınır.
    public void RandevuyuGecmiseTasi(int id)
    {
        using var baglanti = new SqliteConnection($"DataSource={VeritabaniYolu}");
        baglanti.Open();
        using var komut = baglanti.CreateCommand();
        komut.CommandText = "UPDATE Appointments SET StartTime = $start, EndTime = $end WHERE Id = $id";
        var baslangic = DateTime.Today.AddDays(-1).AddHours(10);
        komut.Parameters.AddWithValue("$start", baslangic);
        komut.Parameters.AddWithValue("$end", baslangic.AddMinutes(30));
        komut.Parameters.AddWithValue("$id", id);
        Assert.Equal(1, komut.ExecuteNonQuery());
    }

    private static int BosPortBul()
    {
        using var dinleyici = new TcpListener(IPAddress.Loopback, 0);
        dinleyici.Start();
        return ((IPEndPoint)dinleyici.LocalEndpoint).Port;
    }

    private static string KokuBul()
    {
        var klasor = new DirectoryInfo(AppContext.BaseDirectory);
        while (klasor is not null && !File.Exists(Path.Combine(klasor.FullName, "HasreVet.csproj")))
            klasor = klasor.Parent;
        return klasor?.FullName ?? throw new InvalidOperationException("Proje kökü bulunamadı.");
    }

    private static async Task CalistirAsync(string dosya, string argumanlar, string klasor)
    {
        using var surec = Process.Start(new ProcessStartInfo(dosya, argumanlar)
        {
            WorkingDirectory = klasor, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
        })!;
        var cikti = surec.StandardOutput.ReadToEndAsync();
        var hata = surec.StandardError.ReadToEndAsync();
        await surec.WaitForExitAsync();
        if (surec.ExitCode != 0) throw new InvalidOperationException(await cikti + await hata);
    }
}
