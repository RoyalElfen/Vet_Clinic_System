using System.Globalization;
using System.Text.RegularExpressions;

namespace HasreVet.Servisler.Asistan;

// "bugün", "yarın", "salı" gibi ifadeler Türkiye saatine göre sunucuda tarihe çevrilir.
public static partial class TurkceTarihler
{
    public static readonly CultureInfo Kultur = CultureInfo.GetCultureInfo("tr-TR");

    public static DateTime SimdiGetir(TimeProvider saat) =>
        TimeZoneInfo.ConvertTime(saat.GetUtcNow(), TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).DateTime;

    public static DateOnly? YaziyaGoreTarih(string metin, DateOnly bugun)
    {
        var kucukHarfli = " " + metin.ToLower(Kultur) + " ";
        if (kucukHarfli.Contains("öbür gün") || kucukHarfli.Contains("yarından sonra")) return bugun.AddDays(2);
        if (kucukHarfli.Contains("yarın")) return bugun.AddDays(1);
        if (kucukHarfli.Contains("bugün")) return bugun;

        // Uzun adlar önce aranır: "pazartesi" içinde "pazar", "cumartesi" içinde "cuma" vardır.
        foreach (var (ad, gun) in new[] { ("pazartesi", DayOfWeek.Monday), ("cumartesi", DayOfWeek.Saturday),
            ("salı", DayOfWeek.Tuesday), ("çarşamba", DayOfWeek.Wednesday), ("perşembe", DayOfWeek.Thursday),
            ("cuma", DayOfWeek.Friday), ("pazar", DayOfWeek.Sunday) })
        {
            if (!kucukHarfli.Contains(" " + ad)) continue;
            var gunler = ((int)gun - (int)bugun.DayOfWeek + 7) % 7;
            return bugun.AddDays(gunler == 0 ? 7 : gunler);
        }
        return null;
    }

    public static DateOnly? Cozumle(string? metin, DateOnly bugun)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        return DateOnly.TryParseExact(metin.Trim(), ["yyyy-MM-dd", "dd.MM.yyyy", "d.M.yyyy"], CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var tarih) ? tarih : YaziyaGoreTarih(metin, bugun);
    }

    // Mesajdaki "saat 14", "14:30" veya "14.30" ifadesi. Tarih içindeki noktalar saat sayılmaz.
    public static string? MetindenSaat(string metin)
    {
        var eslesme = SaatIfadesi().Match(metin);
        if (!eslesme.Success) return null;
        var saat = eslesme.Groups["h"].Success ? eslesme.Groups["h"].Value : eslesme.Groups["h2"].Value;
        var dakika = eslesme.Groups["m"].Success ? eslesme.Groups["m"].Value : eslesme.Groups["m2"].Value;
        return Normallestir(saat + ":" + (dakika.Length == 0 ? "00" : dakika));
    }

    public static string? Normallestir(string? metin)
    {
        if (string.IsNullOrWhiteSpace(metin)) return null;
        var temizMetin = metin.Trim().Replace('.', ':');
        if (!temizMetin.Contains(':')) temizMetin += ":00";
        return TimeOnly.TryParseExact(temizMetin, ["H:mm", "HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var saat)
            ? saat.ToString("HH:mm", CultureInfo.InvariantCulture) : null;
    }

    [GeneratedRegex(@"\bsaat\s*(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?|(?<![\d.])(?<h2>\d{1,2}):(?<m2>\d{2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SaatIfadesi();
}
