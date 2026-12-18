using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class EvcilHayvan : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Sahip")]
    [Required(ErrorMessage = "Sahip seçiniz.")]
    public string SahipId { get; set; } = string.Empty;
    public ApplicationUser? Sahip { get; set; }

    [Display(Name = "İsim")]
    [Required(ErrorMessage = "İsim zorunludur.")]
    [StringLength(50, ErrorMessage = "İsim en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Tür")]
    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla {1} karakter olabilir.")]
    public string Tur { get; set; } = string.Empty;

    [Display(Name = "Irk")]
    [StringLength(50, ErrorMessage = "Irk en fazla {1} karakter olabilir.")]
    public string? Irk { get; set; }

    [Display(Name = "Doğum Tarihi")]
    [DataType(DataType.Date)]
    public DateOnly? DogumTarihi { get; set; }

    [Display(Name = "Kilo (kg)")]
    [Range(typeof(decimal), "0.01", "1000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Kilo {1} ile {2} arasında olmalıdır.")]
    public decimal? Agirlik { get; set; }

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = [];
    public ICollection<Randevu> Randevular { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (DogumTarihi > DateOnly.FromDateTime(DateTime.Today))
        {
            yield return new ValidationResult("Doğum tarihi ileri bir tarih olamaz.", [nameof(DogumTarihi)]);
        }
    }
}
