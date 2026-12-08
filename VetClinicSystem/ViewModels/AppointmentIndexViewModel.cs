using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class AppointmentIndexViewModel
{
    public List<AppointmentSummaryDto> Appointments { get; set; } = [];
    public AppointmentStatus? SelectedStatus { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsVeterinarian { get; set; }
    public bool IsCustomer { get; set; }
}
