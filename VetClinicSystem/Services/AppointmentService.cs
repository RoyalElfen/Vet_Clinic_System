using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Data;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;

namespace VetClinicSystem.Services;

public class AppointmentService(ApplicationDbContext context) : IAppointmentService
{
    private static Expression<Func<Appointment, AppointmentSummaryDto>> ToSummaryDto =>
        a => new AppointmentSummaryDto
        {
            Id = a.Id,
            PetName = a.Pet != null ? a.Pet.Name : string.Empty,
            OwnerName = a.Pet != null && a.Pet.Owner != null ? a.Pet.Owner.FullName : string.Empty,
            VeterinarianName = a.Veterinarian != null ? a.Veterinarian.FullName : string.Empty,
            ServiceName = a.Service != null ? a.Service.Name : string.Empty,
            AppointmentDateTime = a.AppointmentDateTime,
            DurationMinutes = a.DurationMinutes,
            Price = a.Price,
            Status = a.Status,
            ExaminationNote = a.ExaminationNote
        };

    public async Task<List<TimeSlotDto>> GetAvailableSlotsAsync(int veterinarianId, int serviceId, DateOnly date)
    {
        var veterinarian = await context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == veterinarianId);

        if (veterinarian is null)
        {
            return [];
        }

        var service = veterinarian.Services.FirstOrDefault(s => s.Id == serviceId);
        if (service is null || service.DurationMinutes <= 0)
        {
            return [];
        }

        var dayAvailabilities = veterinarian.Availabilities
            .Where(a => a.DayOfWeek == date.DayOfWeek && a.StartTime < a.EndTime)
            .OrderBy(a => a.StartTime)
            .ToList();

        if (dayAvailabilities.Count == 0)
        {
            return [];
        }

        var dayStart = date.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var existingAppointments = await context.Appointments
            .AsNoTracking()
            .Where(a =>
                a.VeterinarianId == veterinarianId &&
                a.Status != AppointmentStatus.Rejected &&
                a.AppointmentDateTime >= dayStart &&
                a.AppointmentDateTime < dayEnd)
            .Select(a => new { a.AppointmentDateTime, a.DurationMinutes })
            .ToListAsync();

        var duration = TimeSpan.FromMinutes(service.DurationMinutes);
        var now = DateTime.Now;
        var slots = new List<TimeSlotDto>();

        foreach (var availability in dayAvailabilities)
        {
            var blockStart = date.ToDateTime(availability.StartTime);
            var blockEnd = date.ToDateTime(availability.EndTime);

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

        var pet = await context.Pets
            .AsNoTracking()
            .Include(p => p.Owner)
            .FirstOrDefaultAsync(p => p.Id == dto.PetId);

        if (pet is null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Seçilen evcil hayvan bulunamadı.");
        }

        if (pet.OwnerId != ownerId)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Yalnızca kendi evcil hayvanınız için randevu oluşturabilirsiniz.");
        }

        var veterinarian = await context.Veterinarians
            .AsNoTracking()
            .Include(v => v.Services)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == dto.VeterinarianId);

        if (veterinarian is null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail("Seçilen veteriner hekim bulunamadı.");
        }

        var service = veterinarian.Services.FirstOrDefault(s => s.Id == dto.ServiceId);
        if (service is null)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen veteriner hekim bu hizmeti vermemektedir.");
        }

        var appointmentDate = DateOnly.FromDateTime(dto.AppointmentDateTime);
        var requestedStart = dto.AppointmentDateTime;
        var requestedEnd = requestedStart.AddMinutes(service.DurationMinutes);

        var isWithinWorkingHours = veterinarian.Availabilities
            .Where(a => a.DayOfWeek == appointmentDate.DayOfWeek && a.StartTime < a.EndTime)
            .Any(a =>
            {
                var blockStart = appointmentDate.ToDateTime(a.StartTime);
                var blockEnd = appointmentDate.ToDateTime(a.EndTime);
                return requestedStart >= blockStart && requestedEnd <= blockEnd;
            });

        if (!isWithinWorkingHours)
        {
            return ServiceResult<AppointmentSummaryDto>.Fail(
                "Seçilen tarih ve saat aralığı veteriner hekimin çalışma saatleri dışındadır.");
        }

        var dayStart = appointmentDate.ToDateTime(TimeOnly.MinValue);
        var dayEnd = dayStart.AddDays(1);

        var existingAppointments = await context.Appointments
            .AsNoTracking()
            .Where(a =>
                a.VeterinarianId == dto.VeterinarianId &&
                a.Status != AppointmentStatus.Rejected &&
                a.AppointmentDateTime >= dayStart &&
                a.AppointmentDateTime < dayEnd)
            .Select(a => new { a.AppointmentDateTime, a.DurationMinutes })
            .ToListAsync();

        var hasConflict = existingAppointments.Any(a =>
            requestedStart < a.AppointmentDateTime.AddMinutes(a.DurationMinutes) &&
            a.AppointmentDateTime < requestedEnd);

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

        context.Appointments.Add(appointment);
        await context.SaveChangesAsync();

        var summary = new AppointmentSummaryDto
        {
            Id = appointment.Id,
            PetName = pet.Name,
            OwnerName = pet.Owner?.FullName ?? string.Empty,
            VeterinarianName = veterinarian.FullName,
            ServiceName = service.Name,
            AppointmentDateTime = appointment.AppointmentDateTime,
            DurationMinutes = appointment.DurationMinutes,
            Price = appointment.Price,
            Status = appointment.Status,
            ExaminationNote = appointment.ExaminationNote
        };

        return ServiceResult<AppointmentSummaryDto>.Ok(summary, "Randevu talebiniz başarıyla oluşturuldu.");
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByOwnerAsync(
        string ownerId,
        AppointmentStatus? status = null)
    {
        var query = context.Appointments
            .AsNoTracking()
            .Where(a => a.Pet != null && a.Pet.OwnerId == ownerId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianAsync(
        int veterinarianId,
        AppointmentStatus? status = null)
    {
        var query = context.Appointments
            .AsNoTracking()
            .Where(a => a.VeterinarianId == veterinarianId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAppointmentsByVeterinarianUserIdAsync(
        string userId,
        AppointmentStatus? status = null)
    {
        var query = context.Appointments
            .AsNoTracking()
            .Where(a => a.Veterinarian != null && a.Veterinarian.UserId == userId);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    public async Task<List<AppointmentSummaryDto>> GetAllAppointmentsAsync(AppointmentStatus? status = null)
    {
        var query = context.Appointments
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDateTime)
            .Select(ToSummaryDto)
            .ToListAsync();
    }

    public async Task<AppointmentSummaryDto?> GetAppointmentByIdAsync(int appointmentId)
    {
        return await context.Appointments
            .AsNoTracking()
            .Where(a => a.Id == appointmentId)
            .Select(ToSummaryDto)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> IsAppointmentAssignedToVeterinarianUserAsync(int appointmentId, string veterinarianUserId)
    {
        if (string.IsNullOrWhiteSpace(veterinarianUserId))
        {
            return false;
        }

        return await context.Appointments
            .AsNoTracking()
            .AnyAsync(a => a.Id == appointmentId && a.Veterinarian != null && a.Veterinarian.UserId == veterinarianUserId);
    }

    public async Task<ServiceResult> UpdateStatusAsync(
        int appointmentId,
        AppointmentStatus newStatus,
        string? examinationNote = null)
    {
        if (examinationNote is { Length: > 2000 })
        {
            return ServiceResult.Fail("Muayene notu en fazla 2000 karakter olabilir.");
        }

        var appointment = await context.Appointments.FindAsync(appointmentId);
        if (appointment is null)
        {
            return ServiceResult.Fail("Randevu bulunamadı.");
        }

        appointment.Status = newStatus;

        if (examinationNote is not null)
        {
            appointment.ExaminationNote = string.IsNullOrWhiteSpace(examinationNote)
                ? null
                : examinationNote.Trim();
        }

        await context.SaveChangesAsync();
        return ServiceResult.Ok("Randevu durumu güncellendi.");
    }
}
