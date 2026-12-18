using System.Collections.Concurrent;
using System.Text.Json.Serialization;

namespace HasreVet.Servisler.Asistan;

public record SohbetMesaji([property: JsonPropertyName("role")] string Rol, [property: JsonPropertyName("content")] string Icerik);

// Kullanıcının onayını bekleyen randevu. Onay düğmesi yalnızca Id gönderir; ayrıntılar sunucuda kalır.
public record RandevuOnerisi(string Id, int EvcilHayvanId, int HizmetId, int VeterinerId, string Tarih, string Saat,
    string HayvanAdi, string HizmetAdi, string VeterinerAdi, int SureDakika, decimal Ucret, DateTimeOffset GecerlilikSonu);

public class AsistanOturumu
{
    public const int GecmisSiniri = 8;

    // Aynı kullanıcının iki isteği aynı anda işlenmez.
    public SemaphoreSlim Kilit { get; } = new(1, 1);
    public List<SohbetMesaji> Gecmis { get; } = [];
    public RandevuOnerisi? Oneri { get; set; }

    // Tamamlanmamış randevu/saat isteğinde şimdiye kadar öğrenilen bilgiler (araç adı + isimler).
    public string? TaslakArac { get; set; }
    public Dictionary<string, string> Taslak { get; } = new(StringComparer.OrdinalIgnoreCase);
    public DateTimeOffset SonKullanim { get; set; }

    public void Ekle(string rol, string icerik)
    {
        Gecmis.Add(new SohbetMesaji(rol, icerik.Length > 600 ? icerik[..600] : icerik));
        if (Gecmis.Count > GecmisSiniri) Gecmis.RemoveRange(0, Gecmis.Count - GecmisSiniri);
    }

    public void Temizle()
    {
        Gecmis.Clear();
        Oneri = null;
        TaslagiTemizle();
    }

    public void TaslagiTemizle()
    {
        Taslak.Clear();
        TaslakArac = null;
    }
}

// Konuşmalar yalnızca bellekte, kullanıcı kimliğine göre ve 30 dakika tutulur.
public class AsistanOturumlari(TimeProvider saat)
{
    private static readonly TimeSpan OmurSuresi = TimeSpan.FromMinutes(30);
    private readonly ConcurrentDictionary<string, AsistanOturumu> oturumlar = new();

    public AsistanOturumu Getir(string kullaniciId)
    {
        var simdi = saat.GetUtcNow();
        foreach (var eski in oturumlar.Where(s => simdi - s.Value.SonKullanim > OmurSuresi && s.Value.Kilit.CurrentCount == 1))
            oturumlar.TryRemove(eski);
        var oturum = oturumlar.GetOrAdd(kullaniciId, _ => new AsistanOturumu());
        oturum.SonKullanim = simdi;
        return oturum;
    }
}
