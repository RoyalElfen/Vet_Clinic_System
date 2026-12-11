using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Admin")]
public class VeterinariansController : Controller
{
    private readonly IClinicService _clinicService;

    public VeterinariansController(IClinicService clinicService)
    {
        _clinicService = clinicService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var veterinarians = await _clinicService.GetVeterinariansAsync();
        return View(veterinarians);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var allServices = await _clinicService.GetServicesAsync();
        var model = new VeterinarianCreateViewModel
        {
            AvailableServices = allServices.Select(s => new ServiceCheckboxItem
            {
                ServiceId = s.Id,
                Name = s.Name,
                DurationMinutes = s.DurationMinutes,
                Price = s.Price,
                IsSelected = false
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinarianCreateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateCreateServicesAsync(model);
            return View(model);
        }

        var selectedIds = model.SelectedServiceIds ?? new List<int>();
        var result = await _clinicService.CreateVeterinarianAsync(
            model.FullName,
            model.Email,
            model.Password,
            model.Specialty,
            selectedIds);

        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            await PopulateCreateServicesAsync(model);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var veterinarian = await _clinicService.GetVeterinarianByIdAsync(id);
        if (veterinarian == null)
        {
            TempData["Error"] = "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var allServices = await _clinicService.GetServicesAsync(veterinarian.ClinicId);
        var assignedServiceIds = veterinarian.Services.Select(s => s.Id).ToHashSet();

        var model = new VeterinarianEditViewModel
        {
            Id = veterinarian.Id,
            FullName = veterinarian.FullName,
            Specialty = veterinarian.Specialty,
            Email = veterinarian.User != null ? veterinarian.User.Email : null,
            SelectedServiceIds = assignedServiceIds.ToList(),
            AvailableServices = allServices.Select(s => new ServiceCheckboxItem
            {
                ServiceId = s.Id,
                Name = s.Name,
                DurationMinutes = s.DurationMinutes,
                Price = s.Price,
                IsSelected = assignedServiceIds.Contains(s.Id)
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinarianEditViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await PopulateAvailableServicesAsync(model);
            return View(model);
        }

        var selectedIds = model.SelectedServiceIds ?? new List<int>();
        var result = await _clinicService.UpdateVeterinarianAsync(
            model.Id,
            model.FullName,
            model.Specialty,
            selectedIds);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            await PopulateAvailableServicesAsync(model);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _clinicService.DeleteVeterinarianAsync(id);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
        }
        else
        {
            TempData["Success"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Availabilities(int id)
    {
        var model = await BuildAvailabilityViewModelAsync(id);
        if (model == null)
        {
            TempData["Error"] = "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAvailability(VeterinarianAvailabilityViewModel model)
    {
        if (model.StartTime >= model.EndTime)
        {
            ModelState.AddModelError(nameof(model.EndTime), "Bitiş saati başlangıç saatinden sonra olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            var refreshed = await BuildAvailabilityViewModelAsync(model.VeterinarianId);
            if (refreshed == null)
            {
                TempData["Error"] = "Veteriner hekim bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            refreshed.DayOfWeek = model.DayOfWeek;
            refreshed.StartTime = model.StartTime;
            refreshed.EndTime = model.EndTime;
            return View(nameof(Availabilities), refreshed);
        }

        var result = await _clinicService.AddAvailabilityAsync(
            model.VeterinarianId,
            model.DayOfWeek,
            model.StartTime,
            model.EndTime);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            var refreshed = await BuildAvailabilityViewModelAsync(model.VeterinarianId);
            if (refreshed == null)
            {
                return RedirectToAction(nameof(Index));
            }

            refreshed.DayOfWeek = model.DayOfWeek;
            refreshed.StartTime = model.StartTime;
            refreshed.EndTime = model.EndTime;
            return View(nameof(Availabilities), refreshed);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Availabilities), new { id = model.VeterinarianId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAvailability(int availabilityId, int veterinarianId)
    {
        var result = await _clinicService.DeleteAvailabilityAsync(availabilityId, veterinarianId);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
        }
        else
        {
            TempData["Success"] = result.Message;
        }

        return RedirectToAction(nameof(Availabilities), new { id = veterinarianId });
    }

    private async Task PopulateCreateServicesAsync(VeterinarianCreateViewModel model)
    {
        var allServices = await _clinicService.GetServicesAsync();
        var selectedSet = (model.SelectedServiceIds ?? new List<int>()).ToHashSet();

        model.AvailableServices = allServices.Select(s => new ServiceCheckboxItem
        {
            ServiceId = s.Id,
            Name = s.Name,
            DurationMinutes = s.DurationMinutes,
            Price = s.Price,
            IsSelected = selectedSet.Contains(s.Id)
        }).ToList();
    }

    private async Task PopulateAvailableServicesAsync(VeterinarianEditViewModel model)
    {
        var veterinarian = await _clinicService.GetVeterinarianByIdAsync(model.Id);
        var allServices = await _clinicService.GetServicesAsync(veterinarian != null ? veterinarian.ClinicId : null);
        var selectedSet = (model.SelectedServiceIds ?? new List<int>()).ToHashSet();

        model.Email = veterinarian != null && veterinarian.User != null ? veterinarian.User.Email : null;
        model.AvailableServices = allServices.Select(s => new ServiceCheckboxItem
        {
            ServiceId = s.Id,
            Name = s.Name,
            DurationMinutes = s.DurationMinutes,
            Price = s.Price,
            IsSelected = selectedSet.Contains(s.Id)
        }).ToList();
    }

    private async Task<VeterinarianAvailabilityViewModel?> BuildAvailabilityViewModelAsync(int veterinarianId)
    {
        var veterinarian = await _clinicService.GetVeterinarianByIdAsync(veterinarianId);
        if (veterinarian == null)
        {
            return null;
        }

        var orderedAvailabilities = veterinarian.Availabilities
            .OrderBy(a => a.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)a.DayOfWeek)
            .ThenBy(a => a.StartTime)
            .ToList();

        return new VeterinarianAvailabilityViewModel
        {
            VeterinarianId = veterinarian.Id,
            VeterinarianName = veterinarian.FullName,
            Specialty = veterinarian.Specialty,
            ClinicOpeningTime = veterinarian.Clinic != null ? veterinarian.Clinic.OpeningTime : new TimeOnly(9, 0),
            ClinicClosingTime = veterinarian.Clinic != null ? veterinarian.Clinic.ClosingTime : new TimeOnly(18, 0),
            ExistingAvailabilities = orderedAvailabilities,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = veterinarian.Clinic != null ? veterinarian.Clinic.OpeningTime : new TimeOnly(9, 0),
            EndTime = veterinarian.Clinic != null ? veterinarian.Clinic.ClosingTime : new TimeOnly(17, 0)
        };
    }
}
