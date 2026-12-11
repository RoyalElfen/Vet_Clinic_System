using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public interface IAppointmentService
{
    Task<List<TimeSlotDto>> GetAvailableSlotsAsync(
        int veterinarianId,
        int serviceId,
        DateOnly date,
        int? excludeAppointmentId = null);

    Task<ServiceResult<AppointmentSummaryDto>> CreateAppointmentAsync(string ownerId, CreateAppointmentDto dto);

    Task<ServiceResult<AppointmentSummaryDto>> UpdateAppointmentAsync(
        int appointmentId,
        int serviceId,
        int veterinarianId,
        DateTime appointmentDateTime);

    Task<ServiceResult> DeleteAppointmentAsync(int appointmentId);

    Task<List<AppointmentSummaryDto>> GetAppointmentsByOwnerAsync(string ownerId, AppointmentStatus? status = null);
    Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianAsync(int veterinarianId, AppointmentStatus? status = null);
    Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianUserIdAsync(string userId, AppointmentStatus? status = null);
    Task<List<AppointmentSummaryDto>> GetAllAppointmentsAsync(AppointmentStatus? status = null);
    Task<AppointmentSummaryDto?> GetAppointmentByIdAsync(int appointmentId);
    Task<bool> IsAppointmentAssignedToVeterinarianUserAsync(int appointmentId, string veterinarianUserId);

    Task<ServiceResult> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string? examinationNote = null);

    Task<List<ServiceRevenueReportDto>> GetServiceRevenueReportAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null);
}
