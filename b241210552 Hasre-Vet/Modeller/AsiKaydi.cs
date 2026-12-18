using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class AsiKaydi : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan? EvcilHayvan { get; set; }

    [Display(Name = "Aşı Adı")]
    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla {1} karakter olabilir.")]
    public string AsiAdi { get; set; } = string.Empty;

    [Display(Name = "Uygulama Tarihi")]
    [DataType(DataType.Date)]
    public DateOnly UygulamaTarihi { get; set; }

    [Display(Name = "Sonraki Doz Tarihi")]
    [DataType(DataType.Date)]
    public DateOnly? SonrakiDozTarihi { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (UygulamaTarihi == default)
        {
            yield return new ValidationResult("Uygulama tarihi zorunludur.", [nameof(UygulamaTarihi)]);
        }
        else if (SonrakiDozTarihi <= UygulamaTarihi)
        {
            yield return new ValidationResult("Sonraki doz tarihi uygulama tarihinden sonra olmalıdır.", [nameof(SonrakiDozTarihi)]);
        }
    }
}
