using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class PetService(ApplicationDbContext context) : IPetService
{
    public async Task<List<Pet>> GetPetsByOwnerAsync(string ownerId)
    {
        return await context.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId)
            .Include(p => p.VaccinationRecords.OrderByDescending(v => v.AdministeredDate))
            .Include(p => p.Appointments.OrderByDescending(a => a.AppointmentDateTime))
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<int> GetTotalPetCountAsync()
    {
        return await context.Pets.CountAsync();
    }

    public async Task<Pet?> GetPetByIdAsync(int petId, string? ownerId = null)
    {
        var query = context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords.OrderByDescending(v => v.AdministeredDate))
            .Include(p => p.Appointments.OrderByDescending(a => a.AppointmentDateTime))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(ownerId))
        {
            query = query.Where(p => p.OwnerId == ownerId);
        }

        return await query.FirstOrDefaultAsync(p => p.Id == petId);
    }

    public async Task<ServiceResult<Pet>> AddPetAsync(string ownerId, Pet pet)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return ServiceResult<Pet>.Fail("Hayvan sahibi bilgisi geçersiz.");
        }

        if (pet.BirthDate > DateOnly.FromDateTime(DateTime.Today))
        {
            return ServiceResult<Pet>.Fail("Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        pet.OwnerId = ownerId;
        pet.Name = pet.Name.Trim();
        pet.Species = pet.Species.Trim();
        pet.Breed = pet.Breed.Trim();
        pet.PhotoUrl = string.IsNullOrWhiteSpace(pet.PhotoUrl) ? null : pet.PhotoUrl.Trim();

        context.Pets.Add(pet);
        await context.SaveChangesAsync();

        return ServiceResult<Pet>.Ok(pet, "Evcil hayvan başarıyla eklendi.");
    }

    public async Task<ServiceResult<Pet>> UpdatePetAsync(string ownerId, Pet pet)
    {
        if (pet.BirthDate > DateOnly.FromDateTime(DateTime.Today))
        {
            return ServiceResult<Pet>.Fail("Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        var existing = await context.Pets.FindAsync(pet.Id);
        if (existing is null)
        {
            return ServiceResult<Pet>.Fail("Evcil hayvan bulunamadı.");
        }

        if (existing.OwnerId != ownerId)
        {
            return ServiceResult<Pet>.Fail("Bu evcil hayvanı düzenleme yetkiniz yok.");
        }

        existing.Name = pet.Name.Trim();
        existing.Species = pet.Species.Trim();
        existing.Breed = pet.Breed.Trim();
        existing.BirthDate = pet.BirthDate;
        existing.WeightKg = pet.WeightKg;
        existing.PhotoUrl = string.IsNullOrWhiteSpace(pet.PhotoUrl) ? null : pet.PhotoUrl.Trim();

        await context.SaveChangesAsync();
        return ServiceResult<Pet>.Ok(existing, "Evcil hayvan bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeletePetAsync(int petId, string ownerId)
    {
        var existing = await context.Pets.FindAsync(petId);
        if (existing is null)
        {
            return ServiceResult.Fail("Evcil hayvan bulunamadı.");
        }

        if (existing.OwnerId != ownerId)
        {
            return ServiceResult.Fail("Bu evcil hayvanı silme yetkiniz yok.");
        }

        var hasAppointments = await context.Appointments.AnyAsync(a => a.PetId == petId);
        if (hasAppointments)
        {
            return ServiceResult.Fail("Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.");
        }

        context.Pets.Remove(existing);
        await context.SaveChangesAsync();

        return ServiceResult.Ok("Evcil hayvan başarıyla silindi.");
    }

    public async Task<ServiceResult<VaccinationRecord>> AddVaccinationRecordAsync(
        VaccinationRecord record,
        string? ownerId = null)
    {
        var pet = await context.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == record.PetId);
        if (pet is null)
        {
            return ServiceResult<VaccinationRecord>.Fail("Aşı kaydı eklenecek evcil hayvan bulunamadı.");
        }

        if (!string.IsNullOrWhiteSpace(ownerId) && pet.OwnerId != ownerId)
        {
            return ServiceResult<VaccinationRecord>.Fail("Bu evcil hayvana aşı kaydı ekleme yetkiniz yok.");
        }

        if (record.NextDoseDate.HasValue && record.NextDoseDate.Value < record.AdministeredDate)
        {
            return ServiceResult<VaccinationRecord>.Fail("Sonraki doz tarihi uygulama tarihinden önce olamaz.");
        }

        record.VaccineName = record.VaccineName.Trim();
        record.Notes = string.IsNullOrWhiteSpace(record.Notes) ? null : record.Notes.Trim();

        context.VaccinationRecords.Add(record);
        await context.SaveChangesAsync();

        return ServiceResult<VaccinationRecord>.Ok(record, "Aşı kaydı başarıyla eklendi.");
    }

    public async Task<ServiceResult> DeleteVaccinationRecordAsync(int recordId, string? ownerId = null)
    {
        var existing = await context.VaccinationRecords
            .Include(vr => vr.Pet)
            .FirstOrDefaultAsync(vr => vr.Id == recordId);

        if (existing is null)
        {
            return ServiceResult.Fail("Silinecek aşı kaydı bulunamadı.");
        }

        if (!string.IsNullOrWhiteSpace(ownerId) && existing.Pet?.OwnerId != ownerId)
        {
            return ServiceResult.Fail("Bu aşı kaydını silme yetkiniz yok.");
        }

        context.VaccinationRecords.Remove(existing);
        await context.SaveChangesAsync();

        return ServiceResult.Ok("Aşı kaydı başarıyla silindi.");
    }
}
