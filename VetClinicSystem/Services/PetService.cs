using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class PetService : IPetService
{
    private readonly ApplicationDbContext _context;

    public PetService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Pet>> GetPetsByOwnerAsync(string ownerId)
    {
        return await _context.Pets
            .AsNoTracking()
            .Where(p => p.OwnerId == ownerId)
            .Include(p => p.VaccinationRecords.OrderByDescending(v => v.AdministeredDate))
            .Include(p => p.Appointments.OrderByDescending(a => a.AppointmentDateTime))
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<List<Pet>> SearchPetsByNameAsync(string petName, string? ownerId = null)
    {
        if (string.IsNullOrWhiteSpace(petName))
        {
            return new List<Pet>();
        }

        var search = petName.Trim();
        var query = _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .Include(p => p.VaccinationRecords.OrderByDescending(v => v.AdministeredDate))
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(ownerId))
        {
            query = query.Where(p => p.OwnerId == ownerId);
        }

        query = query.Where(p => EF.Functions.Like(p.Name, "%" + search + "%"));

        return await query
            .OrderBy(p => p.Name)
            .ToListAsync();
    }

    public async Task<int> GetTotalPetCountAsync()
    {
        return await _context.Pets.CountAsync();
    }

    public async Task<Pet?> GetPetByIdAsync(int petId, string? ownerId = null)
    {
        var query = _context.Pets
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

        _context.Pets.Add(pet);
        await _context.SaveChangesAsync();

        return ServiceResult<Pet>.Ok(pet, "Evcil hayvan başarıyla eklendi.");
    }

    public async Task<ServiceResult<Pet>> UpdatePetAsync(string ownerId, Pet pet)
    {
        if (pet.BirthDate > DateOnly.FromDateTime(DateTime.Today))
        {
            return ServiceResult<Pet>.Fail("Doğum tarihi bugünden ileri bir tarih olamaz.");
        }

        var existing = await _context.Pets.FindAsync(pet.Id);
        if (existing == null)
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

        await _context.SaveChangesAsync();
        return ServiceResult<Pet>.Ok(existing, "Evcil hayvan bilgileri güncellendi.");
    }

    public async Task<ServiceResult> DeletePetAsync(int petId, string ownerId)
    {
        var existing = await _context.Pets.FindAsync(petId);
        if (existing == null)
        {
            return ServiceResult.Fail("Evcil hayvan bulunamadı.");
        }

        if (existing.OwnerId != ownerId)
        {
            return ServiceResult.Fail("Bu evcil hayvanı silme yetkiniz yok.");
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.PetId == petId);
        if (hasAppointments)
        {
            return ServiceResult.Fail("Bu evcil hayvana ait randevu kayıtları bulunduğu için silinemez.");
        }

        _context.Pets.Remove(existing);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Evcil hayvan başarıyla silindi.");
    }

    public async Task<VaccinationRecord?> GetVaccinationRecordByIdAsync(int recordId)
    {
        return await _context.VaccinationRecords
            .AsNoTracking()
            .Include(vr => vr.Pet)
            .ThenInclude(p => p!.Owner)
            .FirstOrDefaultAsync(vr => vr.Id == recordId);
    }

    public async Task<ServiceResult<VaccinationRecord>> AddVaccinationRecordAsync(
        VaccinationRecord record,
        string? ownerId = null)
    {
        var pet = await _context.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == record.PetId);
        if (pet == null)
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

        _context.VaccinationRecords.Add(record);
        await _context.SaveChangesAsync();

        return ServiceResult<VaccinationRecord>.Ok(record, "Aşı kaydı başarıyla eklendi.");
    }

    public async Task<ServiceResult<VaccinationRecord>> UpdateVaccinationRecordAsync(
        VaccinationRecord record,
        string? ownerId = null)
    {
        var existing = await _context.VaccinationRecords
            .Include(vr => vr.Pet)
            .FirstOrDefaultAsync(vr => vr.Id == record.Id);

        if (existing == null)
        {
            return ServiceResult<VaccinationRecord>.Fail("Düzenlenecek aşı kaydı bulunamadı.");
        }

        if (!string.IsNullOrWhiteSpace(ownerId) && (existing.Pet == null || existing.Pet.OwnerId != ownerId))
        {
            return ServiceResult<VaccinationRecord>.Fail("Bu aşı kaydını düzenleme yetkiniz yok.");
        }

        if (record.NextDoseDate.HasValue && record.NextDoseDate.Value < record.AdministeredDate)
        {
            return ServiceResult<VaccinationRecord>.Fail("Sonraki doz tarihi uygulama tarihinden önce olamaz.");
        }

        existing.VaccineName = record.VaccineName.Trim();
        existing.AdministeredDate = record.AdministeredDate;
        existing.NextDoseDate = record.NextDoseDate;
        existing.Notes = string.IsNullOrWhiteSpace(record.Notes) ? null : record.Notes.Trim();

        await _context.SaveChangesAsync();
        return ServiceResult<VaccinationRecord>.Ok(existing, "Aşı kaydı başarıyla güncellendi.");
    }

    public async Task<ServiceResult> DeleteVaccinationRecordAsync(int recordId, string? ownerId = null)
    {
        var existing = await _context.VaccinationRecords
            .Include(vr => vr.Pet)
            .FirstOrDefaultAsync(vr => vr.Id == recordId);

        if (existing == null)
        {
            return ServiceResult.Fail("Silinecek aşı kaydı bulunamadı.");
        }

        if (!string.IsNullOrWhiteSpace(ownerId) && existing.Pet?.OwnerId != ownerId)
        {
            return ServiceResult.Fail("Bu aşı kaydını silme yetkiniz yok.");
        }

        _context.VaccinationRecords.Remove(existing);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Aşı kaydı başarıyla silindi.");
    }
}
