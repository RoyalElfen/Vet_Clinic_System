using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetClinicSystem.ViewModels;

public class VaccinationEditViewModel
{
    [Required]
    public int Id { get; set; }

    [Required]
    public int PetId { get; set; }

    [ValidateNever]
    public string PetName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Aşı adı en fazla 150 karakter olabilir.")]
    [Display(Name = "Aşı Adı")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    [Display(Name = "Yapıldığı Tarih")]
    public DateOnly AdministeredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Bir Sonraki Doz Tarihi (Opsiyonel)")]
    public DateOnly? NextDoseDate { get; set; }

    [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")]
    [Display(Name = "Notlar (Opsiyonel)")]
    public string? Notes { get; set; }
}
