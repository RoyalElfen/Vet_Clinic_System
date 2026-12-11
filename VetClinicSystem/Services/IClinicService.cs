using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public interface IClinicService
{
    Task<Clinic?> GetClinicAsync();
    Task<ServiceResult<Clinic>> UpdateClinicAsync(Clinic clinic);

    Task<List<Service>> GetServicesAsync(int? clinicId = null);
    Task<Service?> GetServiceByIdAsync(int serviceId);
    Task<ServiceResult<Service>> AddServiceAsync(Service service);
    Task<ServiceResult<Service>> UpdateServiceAsync(Service service);
    Task<ServiceResult> DeleteServiceAsync(int serviceId);

    Task<List<Veterinarian>> GetVeterinariansAsync(int? serviceId = null);
    Task<Veterinarian?> GetVeterinarianByIdAsync(int veterinarianId);
    Task<Veterinarian?> GetVeterinarianByUserIdAsync(string userId);
    Task<ServiceResult<Veterinarian>> CreateVeterinarianAsync(
        string fullName,
        string email,
        string password,
        string specialty,
        IEnumerable<int> selectedServiceIds);
    Task<ServiceResult<Veterinarian>> UpdateVeterinarianAsync(
        int veterinarianId,
        string fullName,
        string specialty,
        IEnumerable<int> selectedServiceIds);
    Task<ServiceResult> DeleteVeterinarianAsync(int veterinarianId);

    Task<ServiceResult<VeterinarianAvailability>> AddAvailabilityAsync(
        int veterinarianId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime);
    Task<ServiceResult> DeleteAvailabilityAsync(int availabilityId, int? veterinarianId = null);
}
