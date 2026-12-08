using System.ComponentModel.DataAnnotations;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class AppointmentStatusUpdateViewModel
{
    [Required]
    public int AppointmentId { get; set; }

    [Required]
    public AppointmentStatus NewStatus { get; set; }

    [StringLength(2000, ErrorMessage = "Muayene notu en fazla 2000 karakter olabilir.")]
    [Display(Name = "Muayene Notu")]
    public string? ExaminationNote { get; set; }

    public AppointmentStatus? ReturnStatus { get; set; }
}
