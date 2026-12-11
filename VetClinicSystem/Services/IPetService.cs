using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public interface IPetService
{
    Task<List<Pet>> GetPetsByOwnerAsync(string ownerId);
    Task<List<Pet>> SearchPetsByNameAsync(string petName, string? ownerId = null);
    Task<int> GetTotalPetCountAsync();
    Task<Pet?> GetPetByIdAsync(int petId, string? ownerId = null);
    Task<ServiceResult<Pet>> AddPetAsync(string ownerId, Pet pet);
    Task<ServiceResult<Pet>> UpdatePetAsync(string ownerId, Pet pet);
    Task<ServiceResult> DeletePetAsync(int petId, string ownerId);

    Task<VaccinationRecord?> GetVaccinationRecordByIdAsync(int recordId);
    Task<ServiceResult<VaccinationRecord>> AddVaccinationRecordAsync(VaccinationRecord record, string? ownerId = null);
    Task<ServiceResult<VaccinationRecord>> UpdateVaccinationRecordAsync(VaccinationRecord record, string? ownerId = null);
    Task<ServiceResult> DeleteVaccinationRecordAsync(int recordId, string? ownerId = null);
}
