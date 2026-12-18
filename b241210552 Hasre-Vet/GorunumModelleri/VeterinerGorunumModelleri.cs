using System.Text.Json.Serialization;
using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

public class VeterinerTakvimiGorunumModeli
{
    public DateOnly Tarih { get; set; }
    public List<HasreVet.Modeller.Randevu> Randevular { get; set; } = [];
}

public record VeterinerListeOgesi(int Id, string TamAd, string Eposta, string? Telefon, string? FotografYolu,
    List<string> Uzmanliklar, int HizmetSayisi);

public record SecenekOgesi([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("name")] string Ad);

public class VeterinerFormModeli : ProfilFormModeli
{
    public int Id { get; set; }

    [Display(Name = "E-posta")]
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    public string Eposta { get; set; } = string.Empty;

    [Display(Name = "Şifre")]
    [RegularExpression(DogrulamaKurallari.SifreDeseni, ErrorMessage = DogrulamaKurallari.SifreMesaji)]
    [DataType(DataType.Password)]
    public string? Sifre { get; set; }

    [Display(Name = "Şifre Tekrar")]
    [Compare(nameof(Sifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    public string? SifreTekrari { get; set; }

    [Display(Name = "Fotoğraf")]
    public IFormFile? Fotograf { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool FotografiKaldir { get; set; }

    public string? FotografYolu { get; set; }

    [Required(ErrorMessage = "Uzmanlık seçim listesi gönderilmelidir.")]
    public List<int> UzmanlikIdleri { get; set; } = [];
    [Required(ErrorMessage = "Hizmet seçim listesi gönderilmelidir.")]
    public List<int> HizmetIdleri { get; set; } = [];

    public List<SecenekOgesi> UzmanlikSecenekleri { get; set; } = [];
    public List<SecenekOgesi> HizmetSecenekleri { get; set; } = [];
}

public class MusaitlikFormModeli : IValidatableObject
{
    public int Id { get; set; }
    public int VeterinerId { get; set; }

    [Display(Name = "Gün")]
    [Required(ErrorMessage = "Gün seçiniz.")]
    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Geçerli bir gün seçiniz.")]
    public DayOfWeek? Gun { get; set; }

    [Display(Name = "Başlangıç")]
    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [DisplayFormat(DataFormatString = "{0:HH\\:mm}", ApplyFormatInEditMode = true)]
    public TimeOnly? BaslangicZamani { get; set; }

    [Display(Name = "Bitiş")]
    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [DisplayFormat(DataFormatString = "{0:HH\\:mm}", ApplyFormatInEditMode = true)]
    public TimeOnly? BitisZamani { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BitisZamani <= BaslangicZamani)
        {
            yield return new ValidationResult("Bitiş saati başlangıç saatinden sonra olmalıdır.", [nameof(BitisZamani)]);
        }
    }
}

public class MusaitlikSayfaModeli
{
    public string VeterinerAdi { get; set; } = string.Empty;
    public List<MusaitlikFormModeli> Ogeler { get; set; } = [];
    public List<CalismaSaatiGorunumModeli> KlinikSaatleri { get; set; } = [];
    public MusaitlikFormModeli Form { get; set; } = new();
}
