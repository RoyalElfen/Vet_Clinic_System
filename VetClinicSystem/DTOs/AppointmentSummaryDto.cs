using VetClinicSystem.Models;

namespace VetClinicSystem.DTOs;

public class AppointmentSummaryDto
{
    public int Id { get; set; }
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string OwnerId { get; set; } = string.Empty;
    public string OwnerName { get; set; } = string.Empty;
    public int VeterinarianId { get; set; }
    public string VeterinarianUserId { get; set; } = string.Empty;
    public string VeterinarianName { get; set; } = string.Empty;
    public int ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public DateTime AppointmentDateTime { get; set; }
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
    public AppointmentStatus Status { get; set; }
    public string? ExaminationNote { get; set; }
}
