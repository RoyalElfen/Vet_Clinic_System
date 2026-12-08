using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize]
public class AppointmentsController(
    IAppointmentService appointmentService,
    IClinicService clinicService,
    IPetService petService,
    UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status = null)
    {
        var userId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        var isAdmin = User.IsInRole("Admin");
        var isVeterinarian = !isAdmin && User.IsInRole("Veterinarian");
        var isCustomer = !isAdmin && !isVeterinarian;

        List<AppointmentSummaryDto> appointments;
        if (isAdmin)
        {
            appointments = await appointmentService.GetAllAppointmentsAsync(status);
        }
        else if (isVeterinarian)
        {
            appointments = await appointmentService.GetAppointmentsByVeterinarianUserIdAsync(userId, status);
        }
        else
        {
            appointments = await appointmentService.GetAppointmentsByOwnerAsync(userId, status);
        }

        var viewModel = new AppointmentIndexViewModel
        {
            Appointments = appointments,
            SelectedStatus = status,
            IsAdmin = isAdmin,
            IsVeterinarian = isVeterinarian,
            IsCustomer = isCustomer
        };

        return View(viewModel);
    }

    [HttpGet]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> Create(int? petId = null)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var nextDate = DateTime.Today.AddDays(1);
        while (nextDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            nextDate = nextDate.AddDays(1);
        }

        var model = new AppointmentCreateViewModel
        {
            AppointmentDate = DateOnly.FromDateTime(nextDate)
        };

        await PopulateCreateSelectionsAsync(model, ownerId);

        if (petId.HasValue && model.Pets.Any(p => p.Id == petId.Value))
        {
            model.PetId = petId.Value;
        }
        else if (model.Pets.Count == 1)
        {
            model.PetId = model.Pets[0].Id;
        }

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AppointmentCreateViewModel model)
    {
        var ownerId = userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        if (model.AppointmentDate < DateOnly.FromDateTime(DateTime.Today))
        {
            ModelState.AddModelError(nameof(model.AppointmentDate), "Geçmiş bir tarih için randevu alınamaz.");
        }

        if (!ModelState.IsValid || !model.SelectedStartTime.HasValue)
        {
            await PopulateCreateSelectionsAsync(model, ownerId);
            return View(model);
        }

        var dto = new CreateAppointmentDto
        {
            PetId = model.PetId,
            ServiceId = model.ServiceId,
            VeterinarianId = model.VeterinarianId,
            AppointmentDateTime = model.AppointmentDate.ToDateTime(model.SelectedStartTime.Value)
        };

        var result = await appointmentService.CreateAppointmentAsync(ownerId, dto);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateCreateSelectionsAsync(model, ownerId);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> GetVeterinariansByService(int serviceId)
    {
        if (serviceId <= 0)
        {
            return Json(Array.Empty<object>());
        }

        var veterinarians = await clinicService.GetVeterinariansAsync(serviceId);
        var payload = veterinarians.Select(v => new
        {
            id = v.Id,
            fullName = v.FullName,
            specialty = v.Specialty
        });

        return Json(payload);
    }

    [HttpGet]
    [Authorize(Roles = "Customer")]
    public async Task<IActionResult> GetAvailableSlots(int veterinarianId, int serviceId, DateOnly date)
    {
        if (veterinarianId <= 0 || serviceId <= 0)
        {
            return Json(Array.Empty<object>());
        }

        var slots = await appointmentService.GetAvailableSlotsAsync(veterinarianId, serviceId, date);
        var payload = slots.Select(s => new
        {
            startTime = s.StartTime.ToString("HH:mm"),
            endTime = s.EndTime.ToString("HH:mm"),
            isAvailable = s.IsAvailable
        });

        return Json(payload);
    }

    [HttpPost]
    [Authorize(Roles = "Veterinarian,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(AppointmentStatusUpdateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var firstError = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .FirstOrDefault() ?? "Geçersiz istek.";

            TempData["Error"] = firstError;
            return RedirectToAction(nameof(Index), new { status = model.ReturnStatus });
        }

        var existing = await appointmentService.GetAppointmentByIdAsync(model.AppointmentId);
        if (existing is null)
        {
            return NotFound();
        }

        if (User.IsInRole("Veterinarian") && !User.IsInRole("Admin"))
        {
            var userId = userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge();
            }

            var isAssignedToCurrentVet = await appointmentService
                .IsAppointmentAssignedToVeterinarianUserAsync(model.AppointmentId, userId);

            if (!isAssignedToCurrentVet)
            {
                return Forbid();
            }
        }

        var result = await appointmentService.UpdateStatusAsync(
            model.AppointmentId,
            model.NewStatus,
            model.ExaminationNote);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
        }
        else
        {
            TempData["Success"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { status = model.ReturnStatus });
    }

    private async Task PopulateCreateSelectionsAsync(AppointmentCreateViewModel model, string ownerId)
    {
        model.Pets = await petService.GetPetsByOwnerAsync(ownerId);
        model.Services = await clinicService.GetServicesAsync();
        model.Veterinarians = model.ServiceId > 0
            ? await clinicService.GetVeterinariansAsync(model.ServiceId)
            : [];
    }
}
