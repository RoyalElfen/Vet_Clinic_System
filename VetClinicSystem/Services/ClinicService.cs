using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class ClinicService(ApplicationDbContext context) : IClinicService
{
    public async Task<Clinic?> GetClinicAsync()
    {
        return await context.Clinics
            .AsNoTracking()
            .Include(c => c.Services.OrderBy(s => s.Name))
            .Include(c => c.Veterinarians.OrderBy(v => v.FullName))
            .FirstOrDefaultAsync();
    }

    public async Task<ServiceResult<Clinic>> UpdateClinicAsync(Clinic clinic)
    {
        if (clinic.OpeningTime >= clinic.ClosingTime)
        {
            return ServiceResult<Clinic>.Fail("Klinik açılış saati kapanış saatinden önce olmalıdır.");
        }

        var existing = clinic.Id > 0
            ? await context.Clinics.FindAsync(clinic.Id)
            : await context.Clinics.FirstOrDefaultAsync();

        if (existing is null)
        {
            return ServiceResult<Clinic>.Fail("Klinik kaydı bulunamadı.");
        }

        existing.Name = clinic.Name.Trim();
        existing.Address = clinic.Address.Trim();
        existing.Phone = clinic.Phone.Trim();
        existing.OpeningTime = clinic.OpeningTime;
        existing.ClosingTime = clinic.ClosingTime;

        await context.SaveChangesAsync();
        return ServiceResult<Clinic>.Ok(existing, "Klinik bilgileri güncellendi.");
    }

    public async Task<List<Service>> GetServicesAsync(int? clinicId = null)
    {
        var query = context.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .Include(s => s.Veterinarians)
            .AsQueryable();

        if (clinicId.HasValue)
        {
            query = query.Where(s => s.ClinicId == clinicId.Value);
        }

        return await query
            .OrderBy(s => s.Name)
            .ToListAsync();
    }

    public async Task<Service?> GetServiceByIdAsync(int serviceId)
    {
        return await context.Services
            .AsNoTracking()
            .Include(s => s.Clinic)
            .Include(s => s.Veterinarians)
            .FirstOrDefaultAsync(s => s.Id == serviceId);
    }

    public async Task<ServiceResult<Service>> AddServiceAsync(Service service)
    {
        if (service.DurationMinutes <= 0)
        {
            return ServiceResult<Service>.Fail("Hizmet süresi 0 dakikadan büyük olmalıdır.");
        }

        if (service.Price < 0)
        {
            return ServiceResult<Service>.Fail("Hizmet ücreti negatif olamaz.");
        }

        if (service.ClinicId <= 0)
        {
            var defaultClinic = await context.Clinics.AsNoTracking().FirstOrDefaultAsync();
            if (defaultClinic is null)
            {
                return ServiceResult<Service>.Fail("Hizmet eklenebilecek klinik bulunamadı.");
            }

            service.ClinicId = defaultClinic.Id;
        }
        else
        {
            var clinicExists = await context.Clinics.AnyAsync(c => c.Id == service.ClinicId);
            if (!clinicExists)
            {
                return ServiceResult<Service>.Fail("Seçilen klinik bulunamadı.");
            }
        }

        service.Name = service.Name.Trim();
        service.Description = string.IsNullOrWhiteSpace(service.Description)
            ? null
            : service.Description.Trim();

        context.Services.Add(service);
        await context.SaveChangesAsync();

        return ServiceResult<Service>.Ok(service, "Hizmet başarıyla eklendi.");
    }

    public async Task<ServiceResult<Service>> UpdateServiceAsync(Service service)
    {
        if (service.DurationMinutes <= 0)
        {
            return ServiceResult<Service>.Fail("Hizmet süresi 0 dakikadan büyük olmalıdır.");
        }

        if (service.Price < 0)
        {
            return ServiceResult<Service>.Fail("Hizmet ücreti negatif olamaz.");
        }

        var existing = await context.Services.FindAsync(service.Id);
        if (existing is null)
        {
            return ServiceResult<Service>.Fail("Güncellenecek hizmet bulunamadı.");
        }

        existing.Name = service.Name.Trim();
        existing.Description = string.IsNullOrWhiteSpace(service.Description)
            ? null
            : service.Description.Trim();
        existing.DurationMinutes = service.DurationMinutes;
        existing.Price = service.Price;

        await context.SaveChangesAsync();
        return ServiceResult<Service>.Ok(existing, "Hizmet başarıyla güncellendi.");
    }

    public async Task<ServiceResult> DeleteServiceAsync(int serviceId)
    {
        var existing = await context.Services.FindAsync(serviceId);
        if (existing is null)
        {
            return ServiceResult.Fail("Silinecek hizmet bulunamadı.");
        }

        var hasAppointments = await context.Appointments.AnyAsync(a => a.ServiceId == serviceId);
        if (hasAppointments)
        {
            return ServiceResult.Fail("Bu hizmete bağlı randevular bulunduğu için silinemez.");
        }

        context.Services.Remove(existing);
        await context.SaveChangesAsync();

        return ServiceResult.Ok("Hizmet başarıyla silindi.");
    }

    public async Task<List<Veterinarian>> GetVeterinariansAsync(int? serviceId = null)
    {
        var query = context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.Services.OrderBy(s => s.Name))
            .Include(v => v.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime))
            .AsQueryable();

        if (serviceId.HasValue)
        {
            query = query.Where(v => v.Services.Any(s => s.Id == serviceId.Value));
        }

        return await query
            .OrderBy(v => v.FullName)
            .ToListAsync();
    }

    public async Task<Veterinarian?> GetVeterinarianByIdAsync(int veterinarianId)
    {
        return await context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.Services.OrderBy(s => s.Name))
            .Include(v => v.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime))
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);
    }

    public async Task<Veterinarian?> GetVeterinarianByUserIdAsync(string userId)
    {
        return await context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.Services.OrderBy(s => s.Name))
            .Include(v => v.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime))
            .FirstOrDefaultAsync(v => v.UserId == userId);
    }

    public async Task<ServiceResult<Veterinarian>> UpdateVeterinarianAsync(
        int veterinarianId,
        string fullName,
        string specialty,
        IEnumerable<int> selectedServiceIds)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<Veterinarian>.Fail("Veteriner adı soyadı zorunludur.");
        }

        if (string.IsNullOrWhiteSpace(specialty))
        {
            return ServiceResult<Veterinarian>.Fail("Uzmanlık alanı zorunludur.");
        }

        var existing = await context.Veterinarians
            .Include(v => v.User)
            .Include(v => v.Services)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (existing is null)
        {
            return ServiceResult<Veterinarian>.Fail("Veteriner hekim bulunamadı.");
        }

        existing.FullName = fullName.Trim();
        existing.Specialty = specialty.Trim();

        if (existing.User is not null)
        {
            existing.User.FullName = existing.FullName;
        }

        var serviceIdList = selectedServiceIds.Distinct().ToList();
        var selectedServices = serviceIdList.Count > 0
            ? await context.Services
                .Where(s => s.ClinicId == existing.ClinicId && serviceIdList.Contains(s.Id))
                .ToListAsync()
            : [];

        existing.Services.Clear();
        foreach (var service in selectedServices)
        {
            existing.Services.Add(service);
        }

        await context.SaveChangesAsync();
        return ServiceResult<Veterinarian>.Ok(existing, "Veteriner hekim bilgileri ve hizmetleri güncellendi.");
    }

    public async Task<ServiceResult<VeterinarianAvailability>> AddAvailabilityAsync(
        int veterinarianId,
        DayOfWeek dayOfWeek,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        if (startTime >= endTime)
        {
            return ServiceResult<VeterinarianAvailability>.Fail(
                "Başlangıç saati bitiş saatinden önce olmalıdır.");
        }

        var veterinarian = await context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (veterinarian is null)
        {
            return ServiceResult<VeterinarianAvailability>.Fail("Veteriner hekim bulunamadı.");
        }

        if (veterinarian.Clinic is not null &&
            (startTime < veterinarian.Clinic.OpeningTime || endTime > veterinarian.Clinic.ClosingTime))
        {
            return ServiceResult<VeterinarianAvailability>.Fail(
                $"Çalışma saatleri klinik çalışma saatleri ({veterinarian.Clinic.OpeningTime:HH:mm} - {veterinarian.Clinic.ClosingTime:HH:mm}) içinde olmalıdır.");
        }

        var hasOverlap = veterinarian.Availabilities.Any(a =>
            a.DayOfWeek == dayOfWeek &&
            a.StartTime < endTime &&
            startTime < a.EndTime);

        if (hasOverlap)
        {
            return ServiceResult<VeterinarianAvailability>.Fail(
                "Seçilen gün ve saat aralığı mevcut bir çalışma saati ile çakışmaktadır.");
        }

        var availability = new VeterinarianAvailability
        {
            VeterinarianId = veterinarianId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime
        };

        context.VeterinarianAvailabilities.Add(availability);
        await context.SaveChangesAsync();

        return ServiceResult<VeterinarianAvailability>.Ok(availability, "Çalışma saati başarıyla eklendi.");
    }

    public async Task<ServiceResult> DeleteAvailabilityAsync(int availabilityId)
    {
        var existing = await context.VeterinarianAvailabilities.FindAsync(availabilityId);
        if (existing is null)
        {
            return ServiceResult.Fail("Silinecek çalışma saati kaydı bulunamadı.");
        }

        context.VeterinarianAvailabilities.Remove(existing);
        await context.SaveChangesAsync();

        return ServiceResult.Ok("Çalışma saati başarıyla silindi.");
    }
}
