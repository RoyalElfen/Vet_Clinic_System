using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Admin")]
public class ClinicController : Controller
{
    private readonly IClinicService _clinicService;

    public ClinicController(IClinicService clinicService)
    {
        _clinicService = clinicService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var clinic = await _clinicService.GetClinicAsync();
        if (clinic == null)
        {
            TempData["Error"] = "Klinik kaydı bulunamadı.";
            return RedirectToAction("Index", "Home");
        }

        var model = new ClinicEditViewModel
        {
            Id = clinic.Id,
            Name = clinic.Name,
            Address = clinic.Address,
            Phone = clinic.Phone,
            OpeningTime = clinic.OpeningTime,
            ClosingTime = clinic.ClosingTime
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ClinicEditViewModel model)
    {
        if (model.OpeningTime >= model.ClosingTime)
        {
            ModelState.AddModelError(nameof(model.ClosingTime), "Kapanış saati açılış saatinden sonra olmalıdır.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var clinic = new Clinic
        {
            Id = model.Id,
            Name = model.Name,
            Address = model.Address,
            Phone = model.Phone,
            OpeningTime = model.OpeningTime,
            ClosingTime = model.ClosingTime
        };

        var result = await _clinicService.UpdateClinicAsync(clinic);
        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            return View(model);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }
}
