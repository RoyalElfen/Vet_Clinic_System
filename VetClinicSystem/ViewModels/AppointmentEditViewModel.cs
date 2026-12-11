using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class AppointmentEditViewModel
{
    [Required]
    public int Id { get; set; }

    public int PetId { get; set; }

    [ValidateNever]
    public string PetName { get; set; } = string.Empty;

    [ValidateNever]
    public string OwnerName { get; set; } = string.Empty;

    [ValidateNever]
    public bool IsVeterinarianUser { get; set; }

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
    public List<Service> Services { get; set; } = new List<Service>();

    [ValidateNever]
    public List<Veterinarian> Veterinarians { get; set; } = new List<Veterinarian>();
}
