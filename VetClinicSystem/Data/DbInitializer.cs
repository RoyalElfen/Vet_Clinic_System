using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetClinicSystem.Models;

namespace VetClinicSystem.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider serviceProvider)
    {
        var context = serviceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        await context.Database.MigrateAsync();

        string[] roles = new[] { "Admin", "Veterinarian", "Customer" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Şartnamede zorunlu tutulan Sakarya Üniversitesi öğrenci Admin hesapları
        await EnsureUserAsync(
            userManager,
            email: "g231210033@sakarya.edu.tr",
            fullName: "Yunus Emre Kurnalı",
            password: "sau",
            role: "Admin");

        await EnsureUserAsync(
            userManager,
            email: "b241210552@sakarya.edu.tr",
            fullName: "Hasan Yahya Araboğa",
            password: "sau",
            role: "Admin");

        // Ek örnek test hesapları
        await EnsureUserAsync(
            userManager,
            email: "admin@vetclinic.com",
            fullName: "Sistem Yöneticisi",
            password: "Admin123!",
            role: "Admin");

        var drAyseUser = await EnsureUserAsync(
            userManager,
            email: "dr.ayse@vetclinic.com",
            fullName: "Dr. Ayşe Yılmaz",
            password: "Vet123!",
            role: "Veterinarian");

        var drMehmetUser = await EnsureUserAsync(
            userManager,
            email: "dr.mehmet@vetclinic.com",
            fullName: "Dr. Mehmet Kaya",
            password: "Vet123!",
            role: "Veterinarian");

        var customerUser = await EnsureUserAsync(
            userManager,
            email: "musteri@vetclinic.com",
            fullName: "Ahmet Demir",
            password: "User123!",
            role: "Customer");

        var clinic = await context.Clinics.FirstOrDefaultAsync();
        if (clinic == null)
        {
            clinic = new Clinic
            {
                Name = "Pati Sağlık Veteriner Kliniği",
                Address = "Bağdat Caddesi No: 142, Kadıköy, İstanbul",
                Phone = "+90 216 555 0142",
                OpeningTime = new TimeOnly(9, 0),
                ClosingTime = new TimeOnly(18, 0)
            };

            context.Clinics.Add(clinic);
            await context.SaveChangesAsync();
        }

        if (!await context.Services.AnyAsync())
        {
            var services = new List<Service>
            {
                new Service
                {
                    Name = "Genel Muayene",
                    Description = "Kapsamlı fiziksel muayene, ateş ölçümü ve genel sağlık değerlendirmesi.",
                    DurationMinutes = 30,
                    Price = 750.00m,
                    ClinicId = clinic.Id
                },
                new Service
                {
                    Name = "Aşı Uygulaması",
                    Description = "Kuduz, karma, lösemi ve iç-dış parazit aşı uygulamaları.",
                    DurationMinutes = 20,
                    Price = 600.00m,
                    ClinicId = clinic.Id
                },
                new Service
                {
                    Name = "Kısırlaştırma",
                    Description = "Anestezi altında steril ameliyathane ortamında kısırlaştırma operasyonu.",
                    DurationMinutes = 90,
                    Price = 3500.00m,
                    ClinicId = clinic.Id
                },
                new Service
                {
                    Name = "Tırnak ve Bakım",
                    Description = "Tırnak kesimi, kulak temizliği ve genel hijyen bakımı.",
                    DurationMinutes = 25,
                    Price = 400.00m,
                    ClinicId = clinic.Id
                }
            };

            context.Services.AddRange(services);
            await context.SaveChangesAsync();
        }

        if (!await context.Veterinarians.AnyAsync())
        {
            var allServices = await context.Services
                .Where(s => s.ClinicId == clinic.Id)
                .ToListAsync();

            var genelMuayene = allServices.FirstOrDefault(s => s.Name == "Genel Muayene");
            var asiUygulamasi = allServices.FirstOrDefault(s => s.Name == "Aşı Uygulaması");
            var kisirlastirma = allServices.FirstOrDefault(s => s.Name == "Kısırlaştırma");
            var tirnakBakim = allServices.FirstOrDefault(s => s.Name == "Tırnak ve Bakım");

            var drAyseServices = new List<Service>();
            if (genelMuayene != null) drAyseServices.Add(genelMuayene);
            if (asiUygulamasi != null) drAyseServices.Add(asiUygulamasi);
            if (tirnakBakim != null) drAyseServices.Add(tirnakBakim);

            var drMehmetServices = new List<Service>();
            if (genelMuayene != null) drMehmetServices.Add(genelMuayene);
            if (asiUygulamasi != null) drMehmetServices.Add(asiUygulamasi);
            if (kisirlastirma != null) drMehmetServices.Add(kisirlastirma);

            DayOfWeek[] weekdays = new[]
            {
                DayOfWeek.Monday,
                DayOfWeek.Tuesday,
                DayOfWeek.Wednesday,
                DayOfWeek.Thursday,
                DayOfWeek.Friday
            };

            var drAyse = new Veterinarian
            {
                FullName = drAyseUser.FullName,
                Specialty = "İç Hastalıkları ve Aşılama",
                ClinicId = clinic.Id,
                UserId = drAyseUser.Id,
                Services = drAyseServices,
                Availabilities = weekdays.Select(day => new VeterinarianAvailability
                {
                    DayOfWeek = day,
                    StartTime = new TimeOnly(9, 0),
                    EndTime = new TimeOnly(17, 0)
                }).ToList()
            };

            var drMehmet = new Veterinarian
            {
                FullName = drMehmetUser.FullName,
                Specialty = "Cerrahi ve Ortopedi",
                ClinicId = clinic.Id,
                UserId = drMehmetUser.Id,
                Services = drMehmetServices,
                Availabilities = weekdays.Select(day => new VeterinarianAvailability
                {
                    DayOfWeek = day,
                    StartTime = new TimeOnly(10, 0),
                    EndTime = new TimeOnly(18, 0)
                }).ToList()
            };

            context.Veterinarians.AddRange(drAyse, drMehmet);
            await context.SaveChangesAsync();
        }

        if (!await context.Pets.AnyAsync())
        {
            var pet = new Pet
            {
                Name = "Pamuk",
                Species = "Kedi",
                Breed = "British Shorthair",
                BirthDate = new DateOnly(2023, 5, 14),
                WeightKg = 4.2,
                OwnerId = customerUser.Id,
                VaccinationRecords = new List<VaccinationRecord>
                {
                    new VaccinationRecord
                    {
                        VaccineName = "Karma Aşı (FVRCP)",
                        AdministeredDate = new DateOnly(2026, 6, 15),
                        NextDoseDate = new DateOnly(2027, 6, 15),
                        Notes = "Yıllık rutin karma aşı uygulandı, genel durumu iyi."
                    }
                }
            };

            context.Pets.Add(pet);
            await context.SaveChangesAsync();
        }
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string fullName,
        string password,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Kullanıcı oluşturulamadı ({email}): {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
            {
                var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Kullanıcıya rol atanamadı ({email} -> {role}): {errors}");
            }
        }

        return user;
    }
}
