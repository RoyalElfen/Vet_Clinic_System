using System.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetClinicSystem.Models;
using VetClinicSystem.Services;
using VetClinicSystem.ViewModels;

namespace VetClinicSystem.Controllers;

public class HomeController(
    IClinicService clinicService,
    IPetService petService,
    IAppointmentService appointmentService,
    UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var clinic = await clinicService.GetClinicAsync();
        var model = new HomeDashboardViewModel
        {
            Clinic = clinic
        };

        if (User.Identity?.IsAuthenticated != true)
        {
            model.Services = await clinicService.GetServicesAsync(clinic?.Id);
            model.Veterinarians = await clinicService.GetVeterinariansAsync();
            return View(model);
        }

        model.IsAuthenticated = true;
        var currentUser = await userManager.GetUserAsync(User);
        var userId = currentUser?.Id ?? userManager.GetUserId(User) ?? string.Empty;
        model.UserDisplayName = !string.IsNullOrWhiteSpace(currentUser?.FullName)
            ? currentUser.FullName
            : User.Identity?.Name ?? "Kullanıcı";

        if (User.IsInRole("Admin"))
        {
            model.IsAdmin = true;
            var services = await clinicService.GetServicesAsync(clinic?.Id);
            var veterinarians = await clinicService.GetVeterinariansAsync();
            var allAppointments = await appointmentService.GetAllAppointmentsAsync();

            model.AdminServiceCount = services.Count;
            model.AdminVeterinarianCount = veterinarians.Count;
            model.AdminTotalPetCount = await petService.GetTotalPetCountAsync();
            model.AdminTotalAppointmentCount = allAppointments.Count;
            model.AdminPendingAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Pending);
            model.AdminApprovedAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Approved);
            model.AdminCompletedAppointmentCount = allAppointments.Count(a => a.Status == AppointmentStatus.Completed);
            model.AdminRecentAppointments = allAppointments.Take(6).ToList();
        }
        else if (User.IsInRole("Veterinarian"))
        {
            model.IsVeterinarian = true;
            var vetProfile = await clinicService.GetVeterinarianByUserIdAsync(userId);
            model.VeterinarianSpecialty = vetProfile?.Specialty;

            var vetAppointments = await appointmentService.GetAppointmentsByVeterinarianUserIdAsync(userId);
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
            var pets = await petService.GetPetsByOwnerAsync(userId);
            var appointments = await appointmentService.GetAppointmentsByOwnerAsync(userId);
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
