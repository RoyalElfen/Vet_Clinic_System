using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class ClinicService : IClinicService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public ClinicService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<Clinic?> GetClinicAsync()
    {
        return await _context.Clinics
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
            ? await _context.Clinics.FindAsync(clinic.Id)
            : await _context.Clinics.FirstOrDefaultAsync();

        if (existing == null)
        {
            return ServiceResult<Clinic>.Fail("Klinik kaydı bulunamadı.");
        }

        existing.Name = clinic.Name.Trim();
        existing.Address = clinic.Address.Trim();
        existing.Phone = clinic.Phone.Trim();
        existing.OpeningTime = clinic.OpeningTime;
        existing.ClosingTime = clinic.ClosingTime;

        await _context.SaveChangesAsync();
        return ServiceResult<Clinic>.Ok(existing, "Klinik bilgileri güncellendi.");
    }

    public async Task<List<Service>> GetServicesAsync(int? clinicId = null)
    {
        var query = _context.Services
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
        return await _context.Services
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
            var defaultClinic = await _context.Clinics.AsNoTracking().FirstOrDefaultAsync();
            if (defaultClinic == null)
            {
                return ServiceResult<Service>.Fail("Hizmet eklenebilecek klinik bulunamadı.");
            }

            service.ClinicId = defaultClinic.Id;
        }
        else
        {
            var clinicExists = await _context.Clinics.AnyAsync(c => c.Id == service.ClinicId);
            if (!clinicExists)
            {
                return ServiceResult<Service>.Fail("Seçilen klinik bulunamadı.");
            }
        }

        service.Name = service.Name.Trim();
        service.Description = string.IsNullOrWhiteSpace(service.Description)
            ? null
            : service.Description.Trim();

        _context.Services.Add(service);
        await _context.SaveChangesAsync();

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

        var existing = await _context.Services.FindAsync(service.Id);
        if (existing == null)
        {
            return ServiceResult<Service>.Fail("Güncellenecek hizmet bulunamadı.");
        }

        existing.Name = service.Name.Trim();
        existing.Description = string.IsNullOrWhiteSpace(service.Description)
            ? null
            : service.Description.Trim();
        existing.DurationMinutes = service.DurationMinutes;
        existing.Price = service.Price;

        await _context.SaveChangesAsync();
        return ServiceResult<Service>.Ok(existing, "Hizmet başarıyla güncellendi.");
    }

    public async Task<ServiceResult> DeleteServiceAsync(int serviceId)
    {
        var existing = await _context.Services.FindAsync(serviceId);
        if (existing == null)
        {
            return ServiceResult.Fail("Silinecek hizmet bulunamadı.");
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.ServiceId == serviceId);
        if (hasAppointments)
        {
            return ServiceResult.Fail("Bu hizmete bağlı randevular bulunduğu için silinemez.");
        }

        _context.Services.Remove(existing);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Hizmet başarıyla silindi.");
    }

    public async Task<List<Veterinarian>> GetVeterinariansAsync(int? serviceId = null)
    {
        var query = _context.Veterinarians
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
        return await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.Services.OrderBy(s => s.Name))
            .Include(v => v.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime))
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);
    }

    public async Task<Veterinarian?> GetVeterinarianByUserIdAsync(string userId)
    {
        return await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.User)
            .Include(v => v.Services.OrderBy(s => s.Name))
            .Include(v => v.Availabilities.OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime))
            .FirstOrDefaultAsync(v => v.UserId == userId);
    }

    public async Task<ServiceResult<Veterinarian>> CreateVeterinarianAsync(
        string fullName,
        string email,
        string password,
        string specialty,
        IEnumerable<int> selectedServiceIds)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return ServiceResult<Veterinarian>.Fail("Veteriner adı soyadı zorunludur.");
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            return ServiceResult<Veterinarian>.Fail("E-posta adresi zorunludur.");
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            return ServiceResult<Veterinarian>.Fail("Şifre alanı zorunludur.");
        }

        if (string.IsNullOrWhiteSpace(specialty))
        {
            return ServiceResult<Veterinarian>.Fail("Uzmanlık alanı zorunludur.");
        }

        var clinic = await _context.Clinics.FirstOrDefaultAsync();
        if (clinic == null)
        {
            return ServiceResult<Veterinarian>.Fail("Veteriner eklenecek klinik kaydı bulunamadı.");
        }

        var trimmedEmail = email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(trimmedEmail);
        if (existingUser != null)
        {
            return ServiceResult<Veterinarian>.Fail("Bu e-posta adresiyle kayıtlı bir kullanıcı zaten bulunmaktadır.");
        }

        var trimmedFullName = fullName.Trim();
        var newUser = new ApplicationUser
        {
            UserName = trimmedEmail,
            Email = trimmedEmail,
            FullName = trimmedFullName,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        var createUserResult = await _userManager.CreateAsync(newUser, password);
        if (!createUserResult.Succeeded)
        {
            var errors = string.Join(", ", createUserResult.Errors.Select(e => e.Description));
            return ServiceResult<Veterinarian>.Fail($"Kullanıcı hesabı oluşturulamadı: {errors}");
        }

        if (!await _roleManager.RoleExistsAsync("Veterinarian"))
        {
            await _roleManager.CreateAsync(new IdentityRole("Veterinarian"));
        }

        await _userManager.AddToRoleAsync(newUser, "Veterinarian");

        var serviceIdList = selectedServiceIds.Distinct().ToList();
        var selectedServices = serviceIdList.Count > 0
            ? await _context.Services
                .Where(s => s.ClinicId == clinic.Id && serviceIdList.Contains(s.Id))
                .ToListAsync()
            : new List<Service>();

        var veterinarian = new Veterinarian
        {
            FullName = trimmedFullName,
            Specialty = specialty.Trim(),
            ClinicId = clinic.Id,
            UserId = newUser.Id,
            Services = selectedServices
        };

        _context.Veterinarians.Add(veterinarian);
        await _context.SaveChangesAsync();

        return ServiceResult<Veterinarian>.Ok(
            veterinarian,
            "Yeni veteriner hekim ve giriş hesabı başarıyla oluşturuldu.");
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

        var existing = await _context.Veterinarians
            .Include(v => v.User)
            .Include(v => v.Services)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (existing == null)
        {
            return ServiceResult<Veterinarian>.Fail("Veteriner hekim bulunamadı.");
        }

        existing.FullName = fullName.Trim();
        existing.Specialty = specialty.Trim();

        if (existing.User != null)
        {
            existing.User.FullName = existing.FullName;
        }

        var serviceIdList = selectedServiceIds.Distinct().ToList();
        var selectedServices = serviceIdList.Count > 0
            ? await _context.Services
                .Where(s => s.ClinicId == existing.ClinicId && serviceIdList.Contains(s.Id))
                .ToListAsync()
            : new List<Service>();

        existing.Services.Clear();
        foreach (var service in selectedServices)
        {
            existing.Services.Add(service);
        }

        await _context.SaveChangesAsync();
        return ServiceResult<Veterinarian>.Ok(existing, "Veteriner hekim bilgileri ve hizmetleri güncellendi.");
    }

    public async Task<ServiceResult> DeleteVeterinarianAsync(int veterinarianId)
    {
        var existing = await _context.Veterinarians
            .Include(v => v.User)
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (existing == null)
        {
            return ServiceResult.Fail("Silinecek veteriner hekim bulunamadı.");
        }

        var hasAppointments = await _context.Appointments.AnyAsync(a => a.VeterinarianId == veterinarianId);
        if (hasAppointments)
        {
            return ServiceResult.Fail("Bu veteriner hekime ait randevu kayıtları bulunduğu için silinemez.");
        }

        var associatedUser = existing.User;

        existing.Services.Clear();
        _context.Veterinarians.Remove(existing);
        await _context.SaveChangesAsync();

        if (associatedUser != null)
        {
            var isAdminUser = await _userManager.IsInRoleAsync(associatedUser, "Admin");
            var hasPets = await _context.Pets.AnyAsync(p => p.OwnerId == associatedUser.Id);
            if (!isAdminUser && !hasPets)
            {
                await _userManager.DeleteAsync(associatedUser);
            }
        }

        return ServiceResult.Ok("Veteriner hekim ve ilişkili kayıtları başarıyla silindi.");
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

        var veterinarian = await _context.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (veterinarian == null)
        {
            return ServiceResult<VeterinarianAvailability>.Fail("Veteriner hekim bulunamadı.");
        }

        if (veterinarian.Clinic != null &&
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

        _context.VeterinarianAvailabilities.Add(availability);
        await _context.SaveChangesAsync();

        return ServiceResult<VeterinarianAvailability>.Ok(availability, "Çalışma saati başarıyla eklendi.");
    }

    public async Task<ServiceResult> DeleteAvailabilityAsync(int availabilityId, int? veterinarianId = null)
    {
        var existing = await _context.VeterinarianAvailabilities.FindAsync(availabilityId);
        if (existing == null || (veterinarianId.HasValue && existing.VeterinarianId != veterinarianId.Value))
        {
            return ServiceResult.Fail("Silinecek çalışma saati kaydı bulunamadı.");
        }

        _context.VeterinarianAvailabilities.Remove(existing);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Çalışma saati başarıyla silindi.");
    }
}
