using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public interface IAppointmentService
{
    Task<List<TimeSlotDto>> GetAvailableSlotsAsync(int veterinarianId, int serviceId, DateOnly date);
    Task<ServiceResult<AppointmentSummaryDto>> CreateAppointmentAsync(string ownerId, CreateAppointmentDto dto);

    Task<List<AppointmentSummaryDto>> GetAppointmentsByOwnerAsync(string ownerId);
    Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianAsync(int veterinarianId);
    Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianUserIdAsync(string userId);
    Task<List<AppointmentSummaryDto>> GetAllAppointmentsAsync(AppointmentStatus? status = null);
    Task<AppointmentSummaryDto?> GetAppointmentByIdAsync(int appointmentId);

    Task<ServiceResult> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string? examinationNote = null);
}
