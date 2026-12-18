using System.ComponentModel.DataAnnotations;
using HasreVet.Modeller;
using System.Text.Json.Serialization;

namespace HasreVet.GorunumModelleri;

public class YonetimPaneliGorunumModeli
{
    public int UyeSayisi { get; set; }
    public int EvcilHayvanSayisi { get; set; }
    public int VeterinerSayisi { get; set; }
    public int HizmetSayisi { get; set; }
    public int BugunRandevuSayisi { get; set; }
    public int BekleyenSayisi { get; set; }
    public decimal AylikGelir { get; set; }
    public List<SonRandevuGorunumModeli> SonRandevular { get; set; } = [];
}

public record SonRandevuGorunumModeli(DateTime BaslangicZamani, string EvcilHayvan, string Sahip, string Veteriner,
    string Hizmet, decimal Ucret, RandevuDurumu Durum);

public record HizmetIstatistigi([property: JsonPropertyName("serviceId")] int HizmetId, [property: JsonPropertyName("serviceName")] string HizmetAdi, [property: JsonPropertyName("appointmentCount")] int RandevuSayisi, [property: JsonPropertyName("completedCount")] int TamamlananSayisi,
[property: JsonPropertyName("completedRevenue")]     decimal TamamlananGelir);

public class HizmetFormModeli
{
    public int Id { get; set; }

    [Display(Name = "Hizmet Adı")]
    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Açıklama")]
    [StringLength(500, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    public string? Aciklama { get; set; }

    [Display(Name = "Süre (dakika)")]
    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(5, 480, ErrorMessage = "Süre {1} ile {2} dakika arasında olmalıdır.")]
    public int? SureDakika { get; set; }

    [Display(Name = "Ücret (₺)")]
    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(typeof(decimal), "0", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ücret {1} ile {2} arasında olmalıdır.")]
    public decimal? Ucret { get; set; }
}

public class UzmanlikFormModeli
{
    public int Id { get; set; }

    [Display(Name = "Uzmanlık Adı")]
    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;
}

public record UzmanlikListeOgesi(int Id, string Ad, int VeterinerSayisi);

public record SayfalamaGorunumModeli(int Sayfa, int ToplamSayfa, string? Arama);
