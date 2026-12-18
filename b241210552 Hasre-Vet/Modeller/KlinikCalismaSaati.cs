using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class KlinikCalismaSaati : IValidatableObject
{
    public int Id { get; set; }

    public int KlinikId { get; set; }
    public Klinik? Klinik { get; set; }

    [Display(Name = "Gün")]
    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Geçerli bir gün seçiniz.")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Açılış Saati")]
    public TimeOnly? AcilisSaati { get; set; }

    [Display(Name = "Kapanış Saati")]
    public TimeOnly? KapanisSaati { get; set; }

    [Display(Name = "Kapalı")]
    public bool KapaliMi { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (KapaliMi)
        {
            yield break;
        }

        if (AcilisSaati is null || KapanisSaati is null)
        {
            yield return new ValidationResult("Açık günler için açılış ve kapanış saati zorunludur.",
                [nameof(AcilisSaati), nameof(KapanisSaati)]);
        }
        else if (KapanisSaati <= AcilisSaati)
        {
            yield return new ValidationResult("Kapanış saati açılış saatinden sonra olmalıdır.", [nameof(KapanisSaati)]);
        }
    }
}
