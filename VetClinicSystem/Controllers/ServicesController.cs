using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Admin")]
public class ServicesController(IClinicService clinicService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var services = await clinicService.GetServicesAsync();
        return View(services);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var clinic = await clinicService.GetClinicAsync();
        var model = new ServiceFormViewModel
        {
            ClinicId = clinic?.Id ?? 0,
            DurationMinutes = 30
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ServiceFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var service = new Service
        {
            ClinicId = model.ClinicId,
            Name = model.Name,
            Description = model.Description,
            DurationMinutes = model.DurationMinutes,
            Price = model.Price
        };

        var result = await clinicService.AddServiceAsync(service);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var service = await clinicService.GetServiceByIdAsync(id);
        if (service is null)
        {
            TempData["Error"] = "Düzenlenecek hizmet bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        var model = new ServiceFormViewModel
        {
            Id = service.Id,
            ClinicId = service.ClinicId,
            Name = service.Name,
            Description = service.Description,
            DurationMinutes = service.DurationMinutes,
            Price = service.Price
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ServiceFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var service = new Service
        {
            Id = model.Id,
            ClinicId = model.ClinicId,
            Name = model.Name,
            Description = model.Description,
            DurationMinutes = model.DurationMinutes,
            Price = model.Price
        };

        var result = await clinicService.UpdateServiceAsync(service);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var service = await clinicService.GetServiceByIdAsync(id);
        if (service is null)
        {
            TempData["Error"] = "Silinecek hizmet bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(service);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var result = await clinicService.DeleteServiceAsync(id);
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
}
