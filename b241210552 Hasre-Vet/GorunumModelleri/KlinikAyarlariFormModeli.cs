using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

public class KlinikAyarlariFormModeli
{
    [Display(Name = "Klinik Adı")]
    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Klinik adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Adres")]
    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    public string Adres { get; set; } = string.Empty;

    [Display(Name = "Telefon")]
    [Required(ErrorMessage = "Telefon zorunludur.")]
    [RegularExpression(DogrulamaKurallari.TelefonDeseni, ErrorMessage = DogrulamaKurallari.TelefonMesaji)]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    public string Telefon { get; set; } = string.Empty;

    [Required(ErrorMessage = "Haftanın çalışma saatleri gönderilmelidir.")]
    public List<GunSaatiFormModeli> Gunler { get; set; } = [];
}

public class GunSaatiFormModeli : IValidatableObject
{
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açılış")]
    [DisplayFormat(DataFormatString = "{0:HH\\:mm}", ApplyFormatInEditMode = true)]
    public TimeOnly? AcilisSaati { get; set; }

    [Display(Name = "Kapanış")]
    [DisplayFormat(DataFormatString = "{0:HH\\:mm}", ApplyFormatInEditMode = true)]
    public TimeOnly? KapanisSaati { get; set; }

    [Display(Name = "Kapalı")]
    public bool KapaliMi { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (KapaliMi)
        {
            yield break;
        }

        if (AcilisSaati is null)
        {
            yield return new ValidationResult("Açılış saati zorunludur.", [nameof(AcilisSaati)]);
        }

        if (KapanisSaati is null)
        {
            yield return new ValidationResult("Kapanış saati zorunludur.", [nameof(KapanisSaati)]);
        }
        else if (KapanisSaati <= AcilisSaati)
        {
            yield return new ValidationResult("Kapanış saati açılıştan sonra olmalıdır.", [nameof(KapanisSaati)]);
        }
    }
}
