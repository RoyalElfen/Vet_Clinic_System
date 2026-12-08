using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class AppointmentCreateViewModel
{
    [Required(ErrorMessage = "Evcil hayvan seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir evcil hayvan seçiniz.")]
    [Display(Name = "Evcil Hayvan")]
    public int PetId { get; set; }

    [Required(ErrorMessage = "Hizmet seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir hizmet seçiniz.")]
    [Display(Name = "Hizmet")]
    public int ServiceId { get; set; }

    [Required(ErrorMessage = "Veteriner hekim seçimi zorunludur.")]
    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir veteriner hekim seçiniz.")]
    [Display(Name = "Veteriner Hekim")]
    public int VeterinarianId { get; set; }

    [Required(ErrorMessage = "Randevu tarihi zorunludur.")]
    [Display(Name = "Randevu Tarihi")]
    public DateOnly AppointmentDate { get; set; }

    [Required(ErrorMessage = "Lütfen uygun bir saat dilimi seçiniz.")]
    [Display(Name = "Saat Dilimi")]
    public TimeOnly? SelectedStartTime { get; set; }

    [ValidateNever]
    public List<Pet> Pets { get; set; } = [];

    [ValidateNever]
    public List<Service> Services { get; set; } = [];

    [ValidateNever]
    public List<Veterinarian> Veterinarians { get; set; } = [];
}
