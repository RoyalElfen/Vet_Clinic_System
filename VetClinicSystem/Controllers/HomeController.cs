using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

public class HomeController : Controller
{
    private readonly IClinicService _clinicService;
    private readonly IPetService _petService;
    private readonly IAppointmentService _appointmentService;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(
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

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var clinic = await _clinicService.GetClinicAsync();
        var model = new HomeDashboardViewModel
        {
            Clinic = clinic
        };

        if (User.Identity == null || !User.Identity.IsAuthenticated)
        {
            model.Services = await _clinicService.GetServicesAsync(clinic?.Id);
            model.Veterinarians = await _clinicService.GetVeterinariansAsync();
            return View(model);
        }

        model.IsAuthenticated = true;
        var currentUser = await _userManager.GetUserAsync(User);
        var userId = currentUser?.Id ?? _userManager.GetUserId(User) ?? string.Empty;
        model.UserDisplayName = currentUser != null && !string.IsNullOrWhiteSpace(currentUser.FullName)
            ? currentUser.FullName
            : (User.Identity.Name ?? "Kullanıcı");

        if (User.IsInRole("Admin"))
        {
            model.IsAdmin = true;
            var services = await _clinicService.GetServicesAsync(clinic?.Id);
            var veterinarians = await _clinicService.GetVeterinariansAsync();
            var allAppointments = await _appointmentService.GetAllAppointmentsAsync();

            model.AdminServiceCount = services.Count;
            model.AdminVeterinarianCount = veterinarians.Count;
            model.AdminTotalPetCount = await _petService.GetTotalPetCountAsync();
            model.AdminTotalAppointmentCount = allAppointments.Count;
            model.AdminPendingAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Pending);
            model.AdminApprovedAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Approved);
            model.AdminCompletedAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Completed);
            model.AdminRecentAppointments = allAppointments.Take(6).ToList();
        }
        else if (User.IsInRole("Veterinarian"))
        {
            model.IsVeterinarian = true;
            var vetProfile = await _clinicService.GetVeterinarianByUserIdAsync(userId);
            model.VeterinarianSpecialty = vetProfile?.Specialty;

            var vetAppointments = await _appointmentService.GetAppointmentsByVeterinarianUserIdAsync(userId);
            var today = DateOnly.FromDateTime(DateTime.Today);
            var now = DateTime.Now;

            model.VetPendingCount = vetAppointments.Count(a => a.Status == AppointmentStatus.Pending);
            model.VetTodayCount = vetAppointments.Count(a =>
                a.Status != AppointmentStatus.Rejected &&
                DateOnly.FromDateTime(a.AppointmentDateTime) == today);
            model.VetUpcomingCount = vetAppointments.Count(a =>
                a.Status != AppointmentStatus.Rejected &&
                a.AppointmentDateTime >= now);
            model.VetRecentAppointments = vetAppointments.Take(6).ToList();
        }
        else
        {
            model.IsCustomer = true;
            var pets = await _petService.GetPetsByOwnerAsync(userId);
            var appointments = await _appointmentService.GetAppointmentsByOwnerAsync(userId);
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(DateTime.Today);

            model.CustomerPetCount = pets.Count;
            model.CustomerUpcomingAppointments = appointments
                .Where(a => a.Status != AppointmentStatus.Rejected && a.AppointmentDateTime >= now)
                .OrderBy(a => a.AppointmentDateTime)
                .Take(5)
                .ToList();

            model.CustomerVaccinationAlerts = pets
                .SelectMany(p => p.VaccinationRecords
                    .Where(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value <= today.AddDays(30))
                    .Select(v => new VaccinationAlertItem
                    {
                        PetId = p.Id,
                        PetName = p.Name,
                        VaccineName = v.VaccineName,
                        NextDoseDate = v.NextDoseDate!.Value,
                        DaysRemaining = v.NextDoseDate.Value.DayNumber - today.DayNumber
                    }))
                .OrderBy(v => v.DaysRemaining)
                .ToList();
        }

        return View(model);
    }

    [HttpGet]
    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
