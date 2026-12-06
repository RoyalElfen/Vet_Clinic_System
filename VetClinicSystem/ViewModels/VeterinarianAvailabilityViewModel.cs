using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class VeterinarianAvailabilityViewModel
{
    public int VeterinarianId { get; set; }

    [ValidateNever]
    public string VeterinarianName { get; set; } = string.Empty;

    [ValidateNever]
    public string Specialty { get; set; } = string.Empty;

    [ValidateNever]
    public TimeOnly ClinicOpeningTime { get; set; }

    [ValidateNever]
    public TimeOnly ClinicClosingTime { get; set; }

    [ValidateNever]
    public List<VeterinarianAvailability> ExistingAvailabilities { get; set; } = [];

    [Required(ErrorMessage = "Gün seçimi zorunludur.")]
    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [Display(Name = "Başlangıç Saati")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [Display(Name = "Bitiş Saati")]
    public TimeOnly EndTime { get; set; } = new(17, 0);
}
