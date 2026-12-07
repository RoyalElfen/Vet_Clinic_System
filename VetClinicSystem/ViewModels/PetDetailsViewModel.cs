using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class VaccinationCreateViewModel
{
    [Required]
    public int PetId { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(150, ErrorMessage = "Aşı adı en fazla 150 karakter olabilir.")]
    [Display(Name = "Aşı Adı")]
    public string VaccineName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
    [Display(Name = "Uygulama Tarihi")]
    public DateOnly AdministeredDate { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Sonraki Doz Tarihi (Opsiyonel)")]
    public DateOnly? NextDoseDate { get; set; }

    [StringLength(500, ErrorMessage = "Notlar en fazla 500 karakter olabilir.")]
    [Display(Name = "Notlar (Opsiyonel)")]
    public string? Notes { get; set; }
}

public class PetDetailsViewModel
{
    [ValidateNever]
    public Pet Pet { get; set; } = null!;

    public VaccinationCreateViewModel NewVaccination { get; set; } = new();
}
