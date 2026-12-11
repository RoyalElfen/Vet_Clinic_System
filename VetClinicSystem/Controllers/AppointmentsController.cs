using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize]
public class AppointmentsController : Controller
{
    private readonly IAppointmentService _appointmentService;
    private readonly IClinicService _clinicService;
    private readonly IPetService _petService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AppointmentsController(
        IAppointmentService appointmentService,
        IClinicService clinicService,
        IPetService petService,
        UserManager<ApplicationUser> userManager)
    {
        _appointmentService = appointmentService;
        _clinicService = clinicService;
        _petService = petService;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(AppointmentStatus? status = null)
    {
        var userId = _userManager.GetUserId(User);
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
            appointments = await _appointmentService.GetAllAppointmentsAsync(status);
        }
        else if (isVeterinarian)
        {
            appointments = await _appointmentService.GetAppointmentsByVeterinarianUserIdAsync(userId, status);
        }
        else
        {
            appointments = await _appointmentService.GetAppointmentsByOwnerAsync(userId, status);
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
        var ownerId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return Challenge();
        }

        var nextDate = DateTime.Today.AddDays(1);
        while (nextDate.DayOfWeek == DayOfWeek.Saturday || nextDate.DayOfWeek == DayOfWeek.Sunday)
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
        var ownerId = _userManager.GetUserId(User);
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

        var result = await _appointmentService.CreateAppointmentAsync(ownerId, dto);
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
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    public async Task<IActionResult> Edit(int id)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var existing = await _appointmentService.GetAppointmentByIdAsync(id);
        if (existing == null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole("Admin");
        var isVeterinarian = !isAdmin && User.IsInRole("Veterinarian");
        var isCustomer = !isAdmin && !isVeterinarian;

        if (isCustomer && existing.OwnerId != currentUserId)
        {
            return Forbid();
        }

        if (isVeterinarian && existing.VeterinarianUserId != currentUserId)
        {
            return Forbid();
        }

        if (existing.Status != AppointmentStatus.Pending)
        {
            TempData["Error"] = "Yalnızca beklemede (onaylanmamış) durumdaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Index));
        }

        var model = new AppointmentEditViewModel
        {
            Id = existing.Id,
            PetId = existing.PetId,
            PetName = existing.PetName,
            OwnerName = existing.OwnerName,
            IsVeterinarianUser = isVeterinarian,
            ServiceId = existing.ServiceId,
            VeterinarianId = existing.VeterinarianId,
            AppointmentDate = DateOnly.FromDateTime(existing.AppointmentDateTime),
            SelectedStartTime = TimeOnly.FromDateTime(existing.AppointmentDateTime)
        };

        await PopulateEditSelectionsAsync(model, existing);
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AppointmentEditViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var existing = await _appointmentService.GetAppointmentByIdAsync(id);
        if (existing == null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole("Admin");
        var isVeterinarian = !isAdmin && User.IsInRole("Veterinarian");
        var isCustomer = !isAdmin && !isVeterinarian;

        if (isCustomer && existing.OwnerId != currentUserId)
        {
            return Forbid();
        }

        if (isVeterinarian && existing.VeterinarianUserId != currentUserId)
        {
            return Forbid();
        }

        if (existing.Status != AppointmentStatus.Pending)
        {
            TempData["Error"] = "Yalnızca beklemede (onaylanmamış) durumdaki randevular düzenlenebilir.";
            return RedirectToAction(nameof(Index));
        }

        if (isVeterinarian)
        {
            model.VeterinarianId = existing.VeterinarianId;
        }

        model.PetId = existing.PetId;
        model.PetName = existing.PetName;
        model.OwnerName = existing.OwnerName;
        model.IsVeterinarianUser = isVeterinarian;

        if (model.AppointmentDate < DateOnly.FromDateTime(DateTime.Today))
        {
            ModelState.AddModelError(nameof(model.AppointmentDate), "Geçmiş bir tarih için randevu güncellenemez.");
        }

        if (!ModelState.IsValid || !model.SelectedStartTime.HasValue)
        {
            await PopulateEditSelectionsAsync(model, existing);
            return View(model);
        }

        var newDateTime = model.AppointmentDate.ToDateTime(model.SelectedStartTime.Value);
        var result = await _appointmentService.UpdateAppointmentAsync(
            existing.Id,
            model.ServiceId,
            model.VeterinarianId,
            newDateTime);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateEditSelectionsAsync(model, existing);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, AppointmentStatus? returnStatus = null)
    {
        var currentUserId = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(currentUserId))
        {
            return Challenge();
        }

        var existing = await _appointmentService.GetAppointmentByIdAsync(id);
        if (existing == null)
        {
            return NotFound();
        }

        var isAdmin = User.IsInRole("Admin");
        var isCustomer = !isAdmin && User.IsInRole("Customer");

        if (!isAdmin && !isCustomer)
        {
            return Forbid();
        }

        if (isCustomer)
        {
            if (existing.OwnerId != currentUserId)
            {
                return Forbid();
            }

            if (existing.Status != AppointmentStatus.Pending)
            {
                TempData["Error"] = "Yalnızca beklemede olan randevular iptal edilip silinebilir.";
                return RedirectToAction(nameof(Index), new { status = returnStatus });
            }
        }

        var result = await _appointmentService.DeleteAppointmentAsync(id);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
        }
        else
        {
            TempData["Success"] = result.Message;
        }

        return RedirectToAction(nameof(Index), new { status = returnStatus });
    }

    [HttpGet]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    public async Task<IActionResult> GetVeterinariansByService(int serviceId)
    {
        if (serviceId <= 0)
        {
            return Json(Array.Empty<object>());
        }

        var veterinarians = await _clinicService.GetVeterinariansAsync(serviceId);
        var payload = veterinarians.Select(v => new
        {
            id = v.Id,
            fullName = v.FullName,
            specialty = v.Specialty
        });

        return Json(payload);
    }

    [HttpGet]
    [Authorize(Roles = "Customer,Veterinarian,Admin")]
    public async Task<IActionResult> GetAvailableSlots(
        int veterinarianId,
        int serviceId,
        DateOnly date,
        int? excludeAppointmentId = null)
    {
        if (veterinarianId <= 0 || serviceId <= 0)
        {
            return Json(Array.Empty<object>());
        }

        var slots = await _appointmentService.GetAvailableSlotsAsync(
            veterinarianId,
            serviceId,
            date,
            excludeAppointmentId);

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

        var existing = await _appointmentService.GetAppointmentByIdAsync(model.AppointmentId);
        if (existing == null)
        {
            return NotFound();
        }

        if (User.IsInRole("Veterinarian") && !User.IsInRole("Admin"))
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge();
            }

            var isAssignedToCurrentVet = await _appointmentService
                .IsAppointmentAssignedToVeterinarianUserAsync(model.AppointmentId, userId);

            if (!isAssignedToCurrentVet)
            {
                return Forbid();
            }
        }

        var noteToUpdate = model.ExaminationNote;
        if (noteToUpdate == null &&
            Request.HasFormContentType &&
            Request.Form.ContainsKey(nameof(model.ExaminationNote)))
        {
            noteToUpdate = string.Empty;
        }

        var result = await _appointmentService.UpdateStatusAsync(
            model.AppointmentId,
            model.NewStatus,
            noteToUpdate);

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
        model.Pets = await _petService.GetPetsByOwnerAsync(ownerId);
        model.Services = await _clinicService.GetServicesAsync();
        model.Veterinarians = model.ServiceId > 0
            ? await _clinicService.GetVeterinariansAsync(model.ServiceId)
            : new List<Veterinarian>();
    }

    private async Task PopulateEditSelectionsAsync(AppointmentEditViewModel model, AppointmentSummaryDto existing)
    {
        if (model.IsVeterinarianUser)
        {
            var currentVet = await _clinicService.GetVeterinarianByIdAsync(existing.VeterinarianId);
            model.Services = currentVet != null ? currentVet.Services.OrderBy(s => s.Name).ToList() : new List<Service>();
            model.Veterinarians = currentVet != null ? new List<Veterinarian> { currentVet } : new List<Veterinarian>();
        }
        else
        {
            model.Services = await _clinicService.GetServicesAsync();
            model.Veterinarians = model.ServiceId > 0
                ? await _clinicService.GetVeterinariansAsync(model.ServiceId)
                : new List<Veterinarian>();
        }
    }
}
