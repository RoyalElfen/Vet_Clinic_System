using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class Randevu : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    [Display(Name = "Veteriner")]
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Hizmet")]
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    public int KlinikHizmetiId { get; set; }
    public KlinikHizmeti? KlinikHizmeti { get; set; }

    [Display(Name = "Başlangıç Zamanı")]
    public DateTime BaslangicZamani { get; set; }

    [Display(Name = "Bitiş Zamanı")]
    public DateTime BitisZamani { get; set; }

    // Süre ve ücret randevu anındaki değerlerdir; hizmet sonradan değişse de korunur.
    [Display(Name = "Süre (dakika)")]
    [Range(5, 480, ErrorMessage = "Süre {1} ile {2} dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Display(Name = "Ücret")]
    [Range(typeof(decimal), "0", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ücret {1} ile {2} arasında olmalıdır.")]
    public decimal Ucret { get; set; }

    [Display(Name = "Durum")]
    [EnumDataType(typeof(RandevuDurumu), ErrorMessage = "Geçerli bir durum seçiniz.")]
    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Beklemede;

    public ICollection<MuayeneNotu> MuayeneNotlari { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BaslangicZamani == default)
        {
            yield return new ValidationResult("Başlangıç zamanı zorunludur.", [nameof(BaslangicZamani)]);
        }
        else if (BitisZamani <= BaslangicZamani)
        {
            yield return new ValidationResult("Bitiş zamanı başlangıç zamanından sonra olmalıdır.", [nameof(BitisZamani)]);
        }
    }
}
