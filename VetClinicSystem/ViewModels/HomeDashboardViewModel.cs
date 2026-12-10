using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.ViewModels;

public class HomeDashboardViewModel
{
    public bool IsAuthenticated { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsVeterinarian { get; set; }
    public bool IsCustomer { get; set; }
    public string UserDisplayName { get; set; } = string.Empty;

    // Visitor / Public clinic info
    public Clinic? Clinic { get; set; }
    public List<Service> Services { get; set; } = [];
    public List<Veterinarian> Veterinarians { get; set; } = [];

    // Customer Dashboard
    public int CustomerPetCount { get; set; }
    public List<AppointmentSummaryDto> CustomerUpcomingAppointments { get; set; } = [];
    public List<VaccinationAlertItem> CustomerVaccinationAlerts { get; set; } = [];

    // Veterinarian Dashboard
    public string? VeterinarianSpecialty { get; set; }
    public int VetPendingCount { get; set; }
    public int VetTodayCount { get; set; }
    public int VetUpcomingCount { get; set; }
    public List<AppointmentSummaryDto> VetRecentAppointments { get; set; } = [];

    // Admin Dashboard
    public int AdminServiceCount { get; set; }
    public int AdminVeterinarianCount { get; set; }
    public int AdminTotalPetCount { get; set; }
    public int AdminTotalAppointmentCount { get; set; }
    public int AdminPendingAppointmentCount { get; set; }
    public int AdminApprovedAppointmentCount { get; set; }
    public int AdminCompletedAppointmentCount { get; set; }
    public List<AppointmentSummaryDto> AdminRecentAppointments { get; set; } = [];
}

public class VaccinationAlertItem
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string VaccineName { get; set; } = string.Empty;
    public DateOnly NextDoseDate { get; set; }
    public int DaysRemaining { get; set; }
    public bool IsOverdue => DaysRemaining < 0;
}
