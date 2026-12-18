using System.Globalization;

namespace HasreVet.Servisler;

// Klinik verisi küçük olduğu için arama bellekte yapılır; SQLite LIKE Türkçe harflerde büyük/küçük ayrımı yapar.
public class SayfalamaListesi<T>
{
    private static readonly CompareInfo TurkceKarsilastirici = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public List<T> Ogeler { get; private set; } = [];
    public int Sayfa { get; private set; }
    public int ToplamSayfa { get; private set; }
    public string? Arama { get; private set; }

    public static SayfalamaListesi<T> Olustur(IEnumerable<T> kaynak, string? arama, int sayfa, Func<T, string> aramaMetni, int sayfaBoyutu = 8)
    {
        arama = arama?.Trim();
        var filtrelenmis = string.IsNullOrEmpty(arama)
            ? kaynak.ToList()
            : kaynak.Where(x => TurkceKarsilastirici.IndexOf(aramaMetni(x), arama, CompareOptions.IgnoreCase) >= 0).ToList();

        var toplamSayfa = Math.Max(1, (int)Math.Ceiling(filtrelenmis.Count / (double)sayfaBoyutu));
        sayfa = Math.Clamp(sayfa, 1, toplamSayfa);

        return new SayfalamaListesi<T>
        {
            Ogeler = filtrelenmis.Skip((sayfa - 1) * sayfaBoyutu).Take(sayfaBoyutu).ToList(),
            Sayfa = sayfa,
            ToplamSayfa = toplamSayfa,
            Arama = arama
        };
    }

    public static bool AyniAdMi(string a, string b) => TurkceKarsilastirici.Compare(a.Trim(), b.Trim(), CompareOptions.IgnoreCase) == 0;
}
