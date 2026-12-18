using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class VeterinerMusaitligi : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Veteriner")]
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Gün")]
    [EnumDataType(typeof(DayOfWeek), ErrorMessage = "Geçerli bir gün seçiniz.")]
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Başlangıç Saati")]
    public TimeOnly BaslangicZamani { get; set; }

    [Display(Name = "Bitiş Saati")]
    public TimeOnly BitisZamani { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BitisZamani <= BaslangicZamani)
        {
            yield return new ValidationResult("Bitiş saati başlangıç saatinden sonra olmalıdır.", [nameof(BitisZamani)]);
        }
    }
}
