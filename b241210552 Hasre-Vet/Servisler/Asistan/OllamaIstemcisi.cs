using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace HasreVet.Servisler.Asistan;

public record AracCagrisi(string Ad, Dictionary<string, string> Argumanlar);
public record ModelYaniti(string Metin, List<AracCagrisi> AracCagrilari);

// Ollama /api/chat çağrısı. Modele yalnızca sistem talimatı, kısa geçmiş ve araç tanımları gider;
// kullanıcı kimliği, token veya parola gönderilmez.
public partial class OllamaIstemcisi(HttpClient httpIstemcisi, IOptions<AsistanAyarlari> secenekler)
{
    public async Task<ModelYaniti> SohbetAsync(string sistemTalimati, IEnumerable<SohbetMesaji> gecmis, CancellationToken iptalBelirteci,
        string? yalnizcaArac = null)
    {
        var ayarlar = secenekler.Value;
        var mesajlar = new[] { new SohbetMesaji("system", sistemTalimati) }.Concat(gecmis)
            .Select(sohbetMesaji => new { role = sohbetMesaji.Rol, content = sohbetMesaji.Icerik });
        using var yanit = await httpIstemcisi.PostAsJsonAsync(ayarlar.OllamaAdresi, new
        {
            model = ayarlar.Model,
            messages = mesajlar,
            tools = AsistanAraclari.IlgiliAraclar(yalnizcaArac),
            stream = false,
            options = new { temperature = ayarlar.Sicaklik, num_ctx = ayarlar.BaglamUzunlugu, num_predict = 400 }
        }, iptalBelirteci);
        yanit.EnsureSuccessStatusCode();

        using var jsonMetni = JsonDocument.Parse(await yanit.Content.ReadAsStringAsync(iptalBelirteci));
        var mesaj = jsonMetni.RootElement.GetProperty("message");
        var metin = mesaj.TryGetProperty("content", out var icerik) ? icerik.GetString() ?? "" : "";
        var cagrilar = new List<AracCagrisi>();
        if (mesaj.TryGetProperty("tool_calls", out var aracCagrilari) && aracCagrilari.ValueKind == JsonValueKind.Array)
        {
            foreach (var cagri in aracCagrilari.EnumerateArray())
            {
                var function = cagri.GetProperty("function");
                var argumanlar = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (function.TryGetProperty("arguments", out var args) && args.ValueKind == JsonValueKind.Object)
                    foreach (var ozellik in args.EnumerateObject())
                        argumanlar[ozellik.Name] = ozellik.Value.ValueKind == JsonValueKind.String
                            ? ozellik.Value.GetString()! : ozellik.Value.ToString();
                cagrilar.Add(new AracCagrisi(function.GetProperty("name").GetString() ?? "", argumanlar));
            }
        }
        return new ModelYaniti(DusunmeBlogu().Replace(metin, "").Trim(), cagrilar);
    }

    [GeneratedRegex("<think>.*?</think>", RegexOptions.Singleline)]
    private static partial Regex DusunmeBlogu();
}

// Modelin gördüğü araçlar kimlik yerine isim alır; kimlikleri sunucu MCP listeleme araçlarından bulur.
public static class AsistanAraclari
{
    public static readonly object[] Tanimlar =
    [
        AracTanimla("hayvanlarimi_listele", "Kullanıcının kayıtlı hayvanlarını listeler.", []),
        AracTanimla("hizmetleri_listele", "Hizmetleri, ücretlerini ve sürelerini listeler.", []),
        AracTanimla("veterinerleri_listele", "Veterinerleri, uzmanlıklarını ve hizmetlerini listeler.", []),
        AracTanimla("asi_takvimi", "Bir hayvanın aşı geçmişini ve yaklaşan dozlarını getirir.", [], ("hayvan", "Hayvanın adı")),
        AracTanimla("uygun_saatler", "Boş randevu saatlerini getirir.", ["hizmet", "tarih"],
            ("hayvan", "Hayvanın adı"), ("hizmet", "Hizmet adı"), ("tarih", "yyyy-MM-dd"), ("veteriner", "Veteriner adı, isteğe bağlı")),
        AracTanimla("randevu_olustur", "Randevu talebi hazırlar; kullanıcı onay düğmesine basmadan kaydedilmez.",
            ["hayvan", "hizmet", "tarih", "saat"],
            ("hayvan", "Hayvanın adı"), ("hizmet", "Hizmet adı"), ("tarih", "yyyy-MM-dd"), ("saat", "HH:mm"),
            ("veteriner", "Veteriner adı, isteğe bağlı"))
    ];

    // Niyet belliyse küçük modele yalnızca ilgili araç verilir.
    public static object[] IlgiliAraclar(string? ad) => ad is null ? Tanimlar
        : Tanimlar.Where(d => JsonSerializer.Serialize(d).Contains($"\"name\":\"{ad}\"")).ToArray();

    private static object AracTanimla(string ad, string aciklama, string[] zorunlu, params (string Name, string Description)[] parametreler) => new
    {
        type = "function",
        function = new
        {
            name = ad,
            description = aciklama,
            parameters = new
            {
                type = "object",
                properties = parametreler.ToDictionary(p => p.Name, p => new { type = "string", description = p.Description }),
                required = zorunlu
            }
        }
    };
}
