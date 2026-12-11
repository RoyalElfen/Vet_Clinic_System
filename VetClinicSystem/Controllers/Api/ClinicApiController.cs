using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;
using VetClinicSystem.Services;

namespace VetClinicSystem.Controllers.Api;

[ApiController]
[Route("api/clinic")]
public class ClinicApiController : ControllerBase
{
    private readonly IClinicService _clinicService;
    private readonly IPetService _petService;
    private readonly IAppointmentService _appointmentService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ClinicApiController(
        IClinicService clinicService,
        IPetService petService,
        IAppointmentService appointmentService,
        UserManager<ApplicationUser> userManager)
    {
        _clinicService = clinicService;
        _petService = petService;
        _appointmentService = appointmentService;
        _userManager = userManager;
    }

    // GET: /api/clinic/veterinarians?specialty=...
    [HttpGet("veterinarians")]
    public async Task<ActionResult<List<VeterinarianApiDto>>> GetVeterinarians([FromQuery] string? specialty = null)
    {
        var veterinarians = await _clinicService.GetVeterinariansAsync();

        if (!string.IsNullOrWhiteSpace(specialty))
        {
            var filter = specialty.Trim();
            veterinarians = veterinarians
                .Where(v => v.Specialty.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var dtoList = veterinarians.Select(v => new VeterinarianApiDto
        {
            Id = v.Id,
            FullName = v.FullName,
            Specialty = v.Specialty,
            Services = v.Services
                .OrderBy(s => s.Name)
                .Select(s => new VeterinarianServiceApiDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    DurationMinutes = s.DurationMinutes,
                    Price = s.Price
                })
                .ToList(),
            Availabilities = v.Availabilities
                .OrderBy(a => a.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)a.DayOfWeek)
                .ThenBy(a => a.StartTime)
                .Select(a => new VeterinarianAvailabilityApiDto
                {
                    DayOfWeek = GetTurkishDayName(a.DayOfWeek),
                    StartTime = a.StartTime.ToString("HH:mm"),
                    EndTime = a.EndTime.ToString("HH:mm")
                })
                .ToList()
        }).ToList();

        return Ok(dtoList);
    }

    // GET: /api/clinic/available-vets?serviceId=1&date=2026-12-15
    [HttpGet("available-vets")]
    public async Task<ActionResult<List<AvailableVetApiDto>>> GetAvailableVeterinarians(
        [FromQuery] int serviceId,
        [FromQuery] string? date)
    {
        if (serviceId <= 0)
        {
            return BadRequest(new { message = "Geçerli bir hizmet seçilmelidir (serviceId > 0)." });
        }

        if (!TryParseIsoDate(date, out DateOnly parsedDate))
        {
            return BadRequest(new { message = "Geçersiz tarih formatı. Lütfen tarihi 'yyyy-MM-dd' formatında giriniz." });
        }

        var service = await _clinicService.GetServiceByIdAsync(serviceId);
        if (service == null)
        {
            return NotFound(new { message = "Belirtilen hizmet bulunamadı." });
        }

        var veterinarians = await _clinicService.GetVeterinariansAsync(serviceId);
        var availableVets = new List<AvailableVetApiDto>();

        foreach (var vet in veterinarians)
        {
            var allSlots = await _appointmentService.GetAvailableSlotsAsync(vet.Id, serviceId, parsedDate);
            var openSlots = allSlots
                .Where(s => s.IsAvailable)
                .Select(s => new AvailableSlotApiDto
                {
                    StartTime = s.StartTime.ToString("HH:mm"),
                    EndTime = s.EndTime.ToString("HH:mm")
                })
                .ToList();

            if (openSlots.Count > 0)
            {
                availableVets.Add(new AvailableVetApiDto
                {
                    VeterinarianId = vet.Id,
                    FullName = vet.FullName,
                    Specialty = vet.Specialty,
                    AvailableSlots = openSlots
                });
            }
        }

        return Ok(availableVets);
    }

    // GET: /api/clinic/pets/{petId}/vaccinations
    [HttpGet("pets/{petId:int}/vaccinations")]
    [Authorize]
    public async Task<ActionResult<PetVaccinationReportDto>> GetPetVaccinations(int petId)
    {
        if (petId <= 0)
        {
            return BadRequest(new { message = "Geçersiz evcil hayvan kimliği." });
        }

        var pet = await _petService.GetPetByIdAsync(petId);
        if (pet == null)
        {
            return NotFound(new { message = "Evcil hayvan bulunamadı." });
        }

        var currentUserId = _userManager.GetUserId(User);
        var isStaff = User.IsInRole("Admin") || User.IsInRole("Veterinarian");

        if (!isStaff && pet.OwnerId != currentUserId)
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new { message = "Başka bir müşteriye ait evcil hayvanın aşı kayıtlarını görüntüleme yetkiniz yok." });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);

        var pastVaccinations = pet.VaccinationRecords
            .Where(v => v.AdministeredDate <= today)
            .OrderByDescending(v => v.AdministeredDate)
            .Select(v => MapVaccinationItem(v, today))
            .ToList();

        var upcomingVaccinations = pet.VaccinationRecords
            .Where(v => v.NextDoseDate.HasValue)
            .OrderBy(v => v.NextDoseDate!.Value)
            .Select(v => MapVaccinationItem(v, today))
            .ToList();

        var report = new PetVaccinationReportDto
        {
            PetId = pet.Id,
            PetName = pet.Name,
            Species = pet.Species,
            Breed = pet.Breed,
            PastVaccinations = pastVaccinations,
            UpcomingVaccinations = upcomingVaccinations
        };

        return Ok(report);
    }

    // GET: /api/clinic/reports/services?startDate=...&endDate=...
    [HttpGet("reports/services")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<List<ServiceRevenueReportDto>>> GetServiceRevenueReport(
        [FromQuery] string? startDate = null,
        [FromQuery] string? endDate = null)
    {
        DateOnly? parsedStart = null;
        DateOnly? parsedEnd = null;

        if (!string.IsNullOrWhiteSpace(startDate))
        {
            if (!TryParseIsoDate(startDate, out DateOnly startVal))
            {
                return BadRequest(new { message = "Başlangıç tarihi 'yyyy-MM-dd' formatında olmalıdır." });
            }
            parsedStart = startVal;
        }

        if (!string.IsNullOrWhiteSpace(endDate))
        {
            if (!TryParseIsoDate(endDate, out DateOnly endVal))
            {
                return BadRequest(new { message = "Bitiş tarihi 'yyyy-MM-dd' formatında olmalıdır." });
            }
            parsedEnd = endVal;
        }

        if (parsedStart.HasValue && parsedEnd.HasValue && parsedStart.Value > parsedEnd.Value)
        {
            return BadRequest(new { message = "Başlangıç tarihi bitiş tarihinden sonra olamaz." });
        }

        var report = await _appointmentService.GetServiceRevenueReportAsync(parsedStart, parsedEnd);
        return Ok(report);
    }

    // POST: /api/clinic/appointments
    [HttpPost("appointments")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<AppointmentSummaryDto>> CreateAppointment([FromBody] CreateAppointmentDto dto)
    {
        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Unauthorized();
        }

        var result = await _appointmentService.CreateAppointmentAsync(ownerId, dto);
        if (!result.Success || result.Data == null)
        {
            return BadRequest(new { message = result.Message });
        }

        return StatusCode(StatusCodes.Status201Created, result.Data);
    }

    private static VaccinationItemApiDto MapVaccinationItem(VaccinationRecord record, DateOnly today)
    {
        int? daysUntilNext = null;
        string statusText = "Tamamlandı";

        if (record.NextDoseDate.HasValue)
        {
            daysUntilNext = record.NextDoseDate.Value.DayNumber - today.DayNumber;
            if (daysUntilNext.Value < 0)
            {
                statusText = "Süresi Geçti";
            }
            else if (daysUntilNext.Value <= 30)
            {
                statusText = "Yaklaşıyor";
            }
            else
            {
                statusText = "Planlandı";
            }
        }

        return new VaccinationItemApiDto
        {
            Id = record.Id,
            VaccineName = record.VaccineName,
            AdministeredDate = record.AdministeredDate.ToString("yyyy-MM-dd"),
            NextDoseDate = record.NextDoseDate.HasValue ? record.NextDoseDate.Value.ToString("yyyy-MM-dd") : null,
            DaysUntilNextDose = daysUntilNext,
            StatusText = statusText,
            Notes = record.Notes
        };
    }

    private static bool TryParseIsoDate(string? input, out DateOnly parsedDate)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            parsedDate = default;
            return false;
        }

        return DateOnly.TryParseExact(
            input.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsedDate);
    }

    private static string GetTurkishDayName(DayOfWeek day)
    {
        switch (day)
        {
            case DayOfWeek.Monday: return "Pazartesi";
            case DayOfWeek.Tuesday: return "Salı";
            case DayOfWeek.Wednesday: return "Çarşamba";
            case DayOfWeek.Thursday: return "Perşembe";
            case DayOfWeek.Friday: return "Cuma";
            case DayOfWeek.Saturday: return "Cumartesi";
            case DayOfWeek.Sunday: return "Pazar";
            default: return day.ToString();
        }
    }
}
