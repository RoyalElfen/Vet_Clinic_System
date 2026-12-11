using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class AppointmentService : IAppointmentService
{
    private readonly ApplicationDbContext _context;

    public AppointmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<TimeSlotDto>> GetAvailableSlotsAsync(
        int veterinarianId,
        int serviceId,
        DateOnly date,
        int? excludeAppointmentId = null)
    {
        var veterinarian = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (veterinarian == null)
        {
            return new List<TimeSlotDto>();
        }

        var service = veterinarian.Services.FirstOrDefault(s => s.Id == serviceId);
        if (service == null || service.DurationMinutes <= 0)
        {
            return new List<TimeSlotDto>();
        }

        var dayAvailabilities = veterinarian.Availabilities
            .Where(a => a.DayOfWeek == date.DayOfWeek && a.StartTime < a.EndTime)
            .OrderBy(a => a.StartTime)
            .ToList();

        if (dayAvailabilities.Count == 0)
        {
            return new List<TimeSlotDto>();
        }

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var appointmentsQuery = _context.Appointments
            .AsNoTracking()
            .Where(a =>
                a.VeterinarianId == veterinarianId &&
                a.Status != AppointmentStatus.Rejected &&
                a.AppointmentDateTime >= dayStart &&
                a.AppointmentDateTime < dayEnd);

        if (excludeAppointmentId.HasValue)
        {
            appointmentsQuery = appointmentsQuery.Where(a => a.Id != excludeAppointmentId.Value);
        }

        var existingAppointments = await appointmentsQuery.ToListAsync();

        var duration = TimeSpan.FromMinutes(service.DurationMinutes);
        var now = DateTime.Now;
        var slots = new List<TimeSlotDto>();

        foreach (var availability in dayAvailabilities)
        {
            TimeOnly effectiveStart = availability.StartTime;
            TimeOnly effectiveEnd = availability.EndTime;

            if (veterinarian.Clinic != null)
            {
                if (veterinarian.Clinic.OpeningTime > effectiveStart)
                {
                    effectiveStart = veterinarian.Clinic.OpeningTime;
                }
                if (veterinarian.Clinic.ClosingTime < effectiveEnd)
                {
                    effectiveEnd = veterinarian.Clinic.ClosingTime;
                }
            }

            if (effectiveStart >= effectiveEnd)
            {
                continue;
            }

            var blockStart = date.ToDateTime(effectiveStart);
            var blockEnd = date.ToDateTime(effectiveEnd);

            for (var current = blockStart; current.Add(duration) <= blockEnd; current = current.Add(duration))
            {
                var slotEnd = current.Add(duration);
                var hasConflict = existingAppointments.Any(a =>
                    current < a.AppointmentDateTime.AddMinutes(a.DurationMinutes) &&
                    a.AppointmentDateTime < slotEnd);

                slots.Add(new TimeSlotDto
                {
                    StartTime = TimeOnly.FromDateTime(current),
                    EndTime = TimeOnly.FromDateTime(slotEnd),
                    IsAvailable = !hasConflict && current > now
                });
            }
        }

        return slots;
    }

    public async Task<ServiceResult<AppointmentSummaryDto>> CreateAppointmentAsync(
        string ownerId,
        CreateAppointmentDto dto)
    {
        if (dto.AppointmentDateTime <= DateTime.Now)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Geçmiş bir tarih veya saat için randevu oluşturulamaz.");
        }

        var pet = await _context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == dto.PetId);

        if (pet == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Seçilen evcil hayvan bulunamadı.");
        }

        if (pet.OwnerId != ownerId)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Yalnızca kendi evcil hayvanınız için randevu oluşturabilirsiniz.");
        }

        var veterinarian = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == dto.VeterinarianId);

        if (veterinarian == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Seçilen veteriner hekim bulunamadı.");
        }

        var service = veterinarian.Services.FirstOrDefault(s => s.Id == dto.ServiceId);
        if (service == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen veteriner hekim bu hizmeti vermemektedir.");
        }

        var appointmentDate = DateOnly.FromDateTime(dto.AppointmentDateTime);
        var requestedStart = dto.AppointmentDateTime;
        var requestedEnd = requestedStart.AddMinutes(service.DurationMinutes);

        var scheduleError = ValidateWorkingHours(veterinarian, appointmentDate, requestedStart, requestedEnd);
        if (scheduleError != null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(scheduleError);
        }

        var hasConflict = await HasTimeConflictAsync(
            veterinarian.Id,
            appointmentDate,
            requestedStart,
            requestedEnd,
            excludeAppointmentId: null);

        if (hasConflict)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen saat aralığında veteriner hekimin başka bir randevusu bulunmaktadır.");
        }

        var appointment = new Appointment
        {
            PetId = pet.Id,
            VeterinarianId = veterinarian.Id,
            ServiceId = service.Id,
            AppointmentDateTime = dto.AppointmentDateTime,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price,
            Status = AppointmentStatus.Pending
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        var summary = new AppointmentSummaryDto
        {
            Id = appointment.Id,
            PetId = pet.Id,
            PetName = pet.Name,
            OwnerId = pet.OwnerId,
            OwnerName = pet.Owner != null ? pet.Owner.FullName : string.Empty,
            VeterinarianId = veterinarian.Id,
            VeterinarianUserId = veterinarian.UserId,
            VeterinarianName = veterinarian.FullName,
            ServiceId = service.Id,
            ServiceName = service.Name,
            AppointmentDateTime = appointment.AppointmentDateTime,
            DurationMinutes = appointment.DurationMinutes,
            Price = appointment.Price,
            Status = appointment.Status,
            ExaminationNote = appointment.ExaminationNote
        };

        return ServiceResult<AppointmentSummaryDto>.Ok(summary, "Randevu talebiniz başarıyla oluşturuldu.");
    }

    public async Task<ServiceResult<AppointmentSummaryDto>> UpdateAppointmentAsync(
        int appointmentId,
        int serviceId,
        int veterinarianId,
        DateTime appointmentDateTime)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Pet)
            .ThenInclude(p => p!.Owner)
            .FirstOrDefaultAsync(a => a.Id == appointmentId);

        if (appointment == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Düzenlenecek randevu bulunamadı.");
        }

        if (appointment.Status != AppointmentStatus.Pending)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Yalnızca beklemede (onaylanmamış) durumdaki randevular düzenlenebilir.");
        }

        if (appointmentDateTime <= DateTime.Now)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Geçmiş bir tarih veya saat için randevu güncellenemez.");
        }

        var veterinarian = await _context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Clinic)
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (veterinarian == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Seçilen veteriner hekim bulunamadı.");
        }

        var service = veterinarian.Services.FirstOrDefault(s => s.Id == serviceId);
        if (service == null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen veteriner hekim bu hizmeti vermemektedir.");
        }

        var appointmentDate = DateOnly.FromDateTime(appointmentDateTime);
        var requestedStart = appointmentDateTime;
        var requestedEnd = requestedStart.AddMinutes(service.DurationMinutes);

        var scheduleError = ValidateWorkingHours(veterinarian, appointmentDate, requestedStart, requestedEnd);
        if (scheduleError != null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(scheduleError);
        }

        var hasConflict = await HasTimeConflictAsync(
            veterinarian.Id,
            appointmentDate,
            requestedStart,
            requestedEnd,
            excludeAppointmentId: appointment.Id);

        if (hasConflict)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen saat aralığında veteriner hekimin başka bir randevusu bulunmaktadır.");
        }

        appointment.ServiceId = service.Id;
        appointment.VeterinarianId = veterinarian.Id;
        appointment.AppointmentDateTime = appointmentDateTime;
        appointment.DurationMinutes = service.DurationMinutes;
        appointment.Price = service.Price;

        await _context.SaveChangesAsync();

        var summary = new AppointmentSummaryDto
        {
            Id = appointment.Id,
            PetId = appointment.PetId,
            PetName = appointment.Pet != null ? appointment.Pet.Name : string.Empty,
            OwnerId = appointment.Pet != null ? appointment.Pet.OwnerId : string.Empty,
            OwnerName = appointment.Pet != null && appointment.Pet.Owner != null ? appointment.Pet.Owner.FullName : string.Empty,
            VeterinarianId = veterinarian.Id,
            VeterinarianUserId = veterinarian.UserId,
            VeterinarianName = veterinarian.FullName,
            ServiceId = service.Id,
            ServiceName = service.Name,
            AppointmentDateTime = appointment.AppointmentDateTime,
            DurationMinutes = appointment.DurationMinutes,
            Price = appointment.Price,
            Status = appointment.Status,
            ExaminationNote = appointment.ExaminationNote
        };

        return ServiceResult<AppointmentSummaryDto>.Ok(summary, "Randevu bilgileri başarıyla güncellendi.");
    }

    public async Task<ServiceResult> DeleteAppointmentAsync(int appointmentId)
    {
        var appointment = await _context.Appointments.FindAsync(appointmentId);
        if (appointment == null)
        {
            return ServiceResult.Fail("Silinecek randevu bulunamadı.");
        }

        _context.Appointments.Remove(appointment);
        await _context.SaveChangesAsync();

        return ServiceResult.Ok("Randevu başarıyla iptal edildi ve silindi.");
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByOwnerAsync(
        string ownerId,
        AppointmentStatus? status = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Where(a => a.Pet != null && a.Pet.OwnerId == ownerId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(a => new AppointmentSummaryDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianUserId = a.Veterinarian != null ? a.Veterinarian.UserId : string.Empty,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                AppointmentDateTime = a.AppointmentDateTime,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status,
                ExaminationNote = a.ExaminationNote
            })
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianAsync(
        int veterinarianId,
        AppointmentStatus? status = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Where(a => a.VeterinarianId == veterinarianId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(a => new AppointmentSummaryDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianUserId = a.Veterinarian != null ? a.Veterinarian.UserId : string.Empty,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                AppointmentDateTime = a.AppointmentDateTime,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status,
                ExaminationNote = a.ExaminationNote
            })
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianUserIdAsync(
        string userId,
        AppointmentStatus? status = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .Where(a => a.Veterinarian != null && a.Veterinarian.UserId == userId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(a => new AppointmentSummaryDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianUserId = a.Veterinarian != null ? a.Veterinarian.UserId : string.Empty,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                AppointmentDateTime = a.AppointmentDateTime,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status,
                ExaminationNote = a.ExaminationNote
            })
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAllAppointmentsAsync(AppointmentStatus? status = null)
    {
        var query = _context.Appointments
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(a => new AppointmentSummaryDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianUserId = a.Veterinarian != null ? a.Veterinarian.UserId : string.Empty,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                AppointmentDateTime = a.AppointmentDateTime,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status,
                ExaminationNote = a.ExaminationNote
            })
            .ToListAsync();
    }

    public async Task<AppointmentSummaryDto?> GetAppointmentByIdAsync(int appointmentId)
    {
        return await _context.Appointments
            .AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(a => new AppointmentSummaryDto
            {
                Id = a.Id,
                PetId = a.PetId,
                PetName = a.Pet != null ? a.Pet.Name : string.Empty,
                OwnerId = a.Pet != null ? a.Pet.OwnerId : string.Empty,
                OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
                VeterinarianId = a.VeterinarianId,
                VeterinarianUserId = a.Veterinarian != null ? a.Veterinarian.UserId : string.Empty,
                VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
                ServiceId = a.ServiceId,
                ServiceName = a.Service != null ? a.Service.Name : string.Empty,
                AppointmentDateTime = a.AppointmentDateTime,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status,
                ExaminationNote = a.ExaminationNote
            })
            .FirstOrDefaultAsync();
    }

    public async Task<bool> IsAppointmentAssignedToVeterinarianUserAsync(int appointmentId, string veterinarianUserId)
    {
        if (string.IsNullOrWhiteSpace(veterinarianUserId))
        {
            return false;
        }

        return await _context.Appointments
            .AsNoTracking()
            .AnyAsync(a => a.Id == appointmentId && a.Veterinarian != null && a.Veterinarian.UserId == veterinarianUserId);
    }

    public async Task<ServiceResult> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string? examinationNote = null)
    {
        if (examinationNote != null && examinationNote.Length > 2000)
        {
            return ServiceResult.Fail("Muayene notu en fazla 2000 karakter olabilir.");
        }

        var appointment = await _context.Appointments.FindAsync(appointmentId);
        if (appointment == null)
        {
            return ServiceResult.Fail("Randevu bulunamadı.");
        }

        if (newStatus == AppointmentStatus.Approved || newStatus == AppointmentStatus.Completed)
        {
            var appointmentDate = DateOnly.FromDateTime(appointment.AppointmentDateTime);
            var requestedStart = appointment.AppointmentDateTime;
            var requestedEnd = requestedStart.AddMinutes(appointment.DurationMinutes);

            var hasConflict = await HasTimeConflictAsync(
                appointment.VeterinarianId,
                appointmentDate,
                requestedStart,
                requestedEnd,
                excludeAppointmentId: appointment.Id);

            if (hasConflict)
            {
                return ServiceResult.Fail(
                    "Bu saat aralığında veteriner hekimin başka bir aktif randevusu bulunduğu için durum güncellenemez.");
            }
        }

        appointment.Status = newStatus;

        if (newStatus == AppointmentStatus.Completed || examinationNote != null)
        {
            appointment.ExaminationNote = string.IsNullOrWhiteSpace(examinationNote)
                ? null
                : examinationNote.Trim();
        }

        await _context.SaveChangesAsync();
        return ServiceResult.Ok("Randevu durumu güncellendi.");
    }

    public async Task<List<ServiceRevenueReportDto>> GetServiceRevenueReportAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null)
    {
        var appointmentsQuery = _context.Appointments
            .AsNoTracking()
            .Include(a => a.Service)
            .AsQueryable();

        if (startDate.HasValue)
        {
            var startDateTime = startDate.Value.ToDateTime(TimeOnly.MinValue);
            appointmentsQuery = appointmentsQuery.Where(a => a.AppointmentDateTime >= startDateTime);
        }

        if (endDate.HasValue)
        {
            var endExclusiveDateTime = endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            appointmentsQuery = appointmentsQuery.Where(a => a.AppointmentDateTime < endExclusiveDateTime);
        }

        var appointments = await appointmentsQuery.ToListAsync();
        var allServices = await _context.Services
            .AsNoTracking()
            .OrderBy(s => s.Name)
            .ToListAsync();

        var groupedByService = appointments
            .GroupBy(a => a.ServiceId)
            .ToDictionary(
                g => g.Key,
                g => new
                {
                    TotalCount = g.Count(),
                    CompletedCount = g.Count(a => a.Status == AppointmentStatus.Completed),
                    Revenue = g
                        .Where(a => a.Status == AppointmentStatus.Completed)
                        .Sum(a => a.Price)
                });

        var report = allServices
            .Select(service =>
            {
                var stats = groupedByService.ContainsKey(service.Id)
                    ? groupedByService[service.Id]
                    : null;

                return new ServiceRevenueReportDto
                {
                    ServiceId = service.Id,
                    ServiceName = service.Name,
                    TotalAppointments = stats != null ? stats.TotalCount : 0,
                    CompletedAppointments = stats != null ? stats.CompletedCount : 0,
                    TotalRevenue = stats != null ? stats.Revenue : 0m
                };
            })
            .OrderByDescending(r => r.TotalRevenue)
            .ThenByDescending(r => r.TotalAppointments)
            .ThenBy(r => r.ServiceName)
            .ToList();

        return report;
    }

    private static string? ValidateWorkingHours(
        Veterinarian veterinarian,
        DateOnly appointmentDate,
        DateTime requestedStart,
        DateTime requestedEnd)
    {
        if (veterinarian.Clinic != null)
        {
            var clinicOpen = appointmentDate.ToDateTime(veterinarian.Clinic.OpeningTime);
            var clinicClose = appointmentDate.ToDateTime(veterinarian.Clinic.ClosingTime);

            if (requestedStart < clinicOpen || requestedEnd > clinicClose)
            {
                return $"Seçilen saat aralığı klinik çalışma saatleri ({veterinarian.Clinic.OpeningTime:HH:mm} - {veterinarian.Clinic.ClosingTime:HH:mm}) dışındadır.";
            }
        }

        var dayAvailabilities = veterinarian.Availabilities
            .Where(a => a.DayOfWeek == appointmentDate.DayOfWeek && a.StartTime < a.EndTime)
            .ToList();

        bool isWithinWorkingHours = false;
        foreach (var availability in dayAvailabilities)
        {
            TimeOnly effectiveStart = availability.StartTime;
            TimeOnly effectiveEnd = availability.EndTime;

            if (veterinarian.Clinic != null)
            {
                if (veterinarian.Clinic.OpeningTime > effectiveStart)
                {
                    effectiveStart = veterinarian.Clinic.OpeningTime;
                }
                if (veterinarian.Clinic.ClosingTime < effectiveEnd)
                {
                    effectiveEnd = veterinarian.Clinic.ClosingTime;
                }
            }

            if (effectiveStart >= effectiveEnd)
            {
                continue;
            }

            var blockStart = appointmentDate.ToDateTime(effectiveStart);
            var blockEnd = appointmentDate.ToDateTime(effectiveEnd);

            if (requestedStart >= blockStart && requestedEnd <= blockEnd)
            {
                isWithinWorkingHours = true;
                break;
            }
        }

        if (!isWithinWorkingHours)
        {
            return "Seçilen tarih ve saat aralığı veteriner hekimin çalışma saatleri dışındadır.";
        }

        return null;
    }

    private async Task<bool> HasTimeConflictAsync(
        int veterinarianId,
        DateOnly appointmentDate,
        DateTime requestedStart,
        DateTime requestedEnd,
        int? excludeAppointmentId)
    {
        var dayStart = appointmentDate.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var query = _context.Appointments
            .AsNoTracking()
            .Where(a =>
                a.VeterinarianId == veterinarianId &&
                a.Status != AppointmentStatus.Rejected &&
                a.AppointmentDateTime >= dayStart &&
                a.AppointmentDateTime < dayEnd);

        if (excludeAppointmentId.HasValue)
        {
            query = query.Where(a => a.Id != excludeAppointmentId.Value);
        }

        var existingAppointments = await query.ToListAsync();

        return existingAppointments.Any(a =>
            requestedStart < a.AppointmentDateTime.AddMinutes(a.DurationMinutes) &&
            a.AppointmentDateTime < requestedEnd);
    }
}
