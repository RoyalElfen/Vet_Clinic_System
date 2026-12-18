using System.Text.Json.Serialization;
namespace HasreVet.GorunumModelleri;

public class AnaSayfaGorunumModeli
{
    public KlinikGorunumModeli? Klinik { get; set; }
    public List<CalismaSaatiGorunumModeli> CalismaSaatleri { get; set; } = [];
    public List<HizmetGorunumModeli> Hizmetler { get; set; } = [];
    public List<VeterinerGorunumModeli> Veterinerler { get; set; } = [];
}

public record KlinikGorunumModeli(string Ad, string Adres, string Telefon);

public record CalismaSaatiGorunumModeli(DayOfWeek Gun, TimeOnly? Acilis, TimeOnly? Kapanis, bool KapaliMi);

public record HizmetGorunumModeli(string Ad, string? Aciklama, int SureDakika, decimal Ucret, string Simge);

public record VeterinerGorunumModeli(string TamAd, string? FotografYolu, List<string> Uzmanliklar);

// MCP listeleme araçlarının yanıt modelleri.
public record HizmetRehberOgesi([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("name")] string Ad, [property: JsonPropertyName("durationMinutes")] int SureDakika, [property: JsonPropertyName("price")] decimal Ucret);

public record VeterinerRehberOgesi([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("name")] string Ad, [property: JsonPropertyName("specialties")] List<string> Uzmanliklar, [property: JsonPropertyName("services")] List<SecenekOgesi> Hizmetler);
