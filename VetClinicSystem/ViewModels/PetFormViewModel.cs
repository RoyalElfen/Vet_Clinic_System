using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetClinicSystem.ViewModels;

public class PetFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Evcil hayvan adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Evcil hayvan adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Evcil Hayvan Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Tür alanı zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla 50 karakter olabilir.")]
    [Display(Name = "Tür")]
    public string Species { get; set; } = string.Empty;

    [Required(ErrorMessage = "Irk alanı zorunludur.")]
    [StringLength(100, ErrorMessage = "Irk en fazla 100 karakter olabilir.")]
    [Display(Name = "Irk")]
    public string Breed { get; set; } = string.Empty;

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum Tarihi")]
    public DateOnly BirthDate { get; set; } = DateOnly.FromDateTime(DateTime.Today.AddYears(-1));

    [Required(ErrorMessage = "Kilo bilgisi zorunludur.")]
    [Range(0.01, 1000.0, ErrorMessage = "Kilo 0,01 ile 1000 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public double WeightKg { get; set; }

    [ValidateNever]
    public string? ExistingPhotoUrl { get; set; }

    [Display(Name = "Fotoğraf (Opsiyonel)")]
    public IFormFile? PhotoFile { get; set; }
}
