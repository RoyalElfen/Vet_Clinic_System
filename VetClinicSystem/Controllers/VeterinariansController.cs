using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Admin")]
public class VeterinariansController(IClinicService clinicService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var veterinarians = await clinicService.GetVeterinariansAsync();
        return View(veterinarians);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var veterinarian = await clinicService.GetVeterinarianByIdAsync(id);
        if (veterinarian is null)
        {
            TempData["Error"] = "Veteriner hekim bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var allServices = await clinicService.GetServicesAsync(veterinarian.ClinicId);
        var assignedServiceIds = veterinarian.Services.Select(s => s.Id).ToHashSet();

        var model = new VeterinarianEditViewModel
        {
            Id = veterinarian.Id,
            FullName = veterinarian.FullName,
            Specialty = veterinarian.Specialty,
            Email = veterinarian.User?.Email,
            SelectedServiceIds = [.. assignedServiceIds],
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

        var result = await clinicService.UpdateVeterinarianAsync(
            model.Id,
            model.FullName,
            model.Specialty,
            model.SelectedServiceIds ?? []);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            await PopulateAvailableServicesAsync(model);
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Availabilities(int id)
    {
        var model = await BuildAvailabilityViewModelAsync(id);
        if (model is null)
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
            if (refreshed is null)
            {
                TempData["Error"] = "Veteriner hekim bulunamadı.";
                return RedirectToAction(nameof(Index));
            }

            refreshed.DayOfWeek = model.DayOfWeek;
            refreshed.StartTime = model.StartTime;
            refreshed.EndTime = model.EndTime;
            return View(nameof(Availabilities), refreshed);
        }

        var result = await clinicService.AddAvailabilityAsync(
            model.VeterinarianId,
            model.DayOfWeek,
            model.StartTime,
            model.EndTime);

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            var refreshed = await BuildAvailabilityViewModelAsync(model.VeterinarianId);
            if (refreshed is null)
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
        var result = await clinicService.DeleteAvailabilityAsync(availabilityId);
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

    private async Task PopulateAvailableServicesAsync(VeterinarianEditViewModel model)
    {
        var veterinarian = await clinicService.GetVeterinarianByIdAsync(model.Id);
        var allServices = await clinicService.GetServicesAsync(veterinarian?.ClinicId);
        var selectedSet = (model.SelectedServiceIds ?? []).ToHashSet();

        model.Email = veterinarian?.User?.Email;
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
        var veterinarian = await clinicService.GetVeterinarianByIdAsync(veterinarianId);
        if (veterinarian is null)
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
            ClinicOpeningTime = veterinarian.Clinic?.OpeningTime ?? new TimeOnly(9, 0),
            ClinicClosingTime = veterinarian.Clinic?.ClosingTime ?? new TimeOnly(18, 0),
            ExistingAvailabilities = orderedAvailabilities,
            DayOfWeek = DayOfWeek.Monday,
            StartTime = veterinarian.Clinic?.OpeningTime ?? new TimeOnly(9, 0),
            EndTime = veterinarian.Clinic?.ClosingTime ?? new TimeOnly(17, 0)
        };
    }
}
