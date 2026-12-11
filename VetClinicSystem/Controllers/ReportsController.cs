using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Services;

namespace VetClinicSystem.Controllers;

[Authorize(Roles = "Admin")]
public class ReportsController : Controller
{
    private readonly IClinicService _clinicService;

    public ReportsController(IClinicService clinicService)
    {
        _clinicService = clinicService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var services = await _clinicService.GetServicesAsync();
        return View(services);
    }
}
