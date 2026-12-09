using System.ComponentModel;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VetClinicSystem.Data;
using VetClinicSystem.Models;
using VetClinicSystem.Services;

namespace VetClinicSystem.McpTools;

[McpServerToolType]
public class ClinicMcpTools(IServiceScopeFactory scopeFactory)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly CultureInfo TurkishCulture = new("tr-TR");

    [McpServerTool(Name = "GetClinicInfoAndServices", ReadOnly = true)]
    [Description("Veteriner kliniğinin genel bilgilerini (ad, adres, telefon, açılış ve kapanış saatleri) ve klinikte sunulan tüm hizmetlerin listesini (Id, ad, açıklama, süre ve ücret) döndürür.")]
    public async Task<string> GetClinicInfoAndServices()
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var clinicService = scope.ServiceProvider.GetRequiredService<IClinicService>();

            var clinic = await clinicService.GetClinicAsync();
            if (clinic is null)
            {
                return ToJson(new
                {
                    success = false,
                    message = "Kayıtlı klinik bilgisi bulunamadı."
                });
            }

            var services = await clinicService.GetServicesAsync(clinic.Id);

            return ToJson(new
            {
                success = true,
                clinic = new
                {
                    id = clinic.Id,
                    name = clinic.Name,
                    address = clinic.Address,
                    phone = clinic.Phone,
                    openingTime = clinic.OpeningTime.ToString("HH:mm"),
                    closingTime = clinic.ClosingTime.ToString("HH:mm")
                },
                serviceCount = services.Count,
                services = services.Select(s => new
                {
                    id = s.Id,
                    name = s.Name,
                    description = s.Description,
                    durationMinutes = s.DurationMinutes,
                    price = s.Price
                })
            });
        }
        catch (Exception ex)
        {
            return ToErrorJson($"Klinik ve hizmet bilgileri alınırken bir hata oluştu: {ex.Message}");
        }
    }

    [McpServerTool(Name = "GetVeterinarians", ReadOnly = true)]
    [Description("Klinikte görev yapan tüm veteriner hekimleri; Id, ad soyad, uzmanlık alanı, verebildikleri hizmetler ve haftalık çalışma gün/saatleriyle birlikte listeler.")]
    public async Task<string> GetVeterinarians()
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var clinicService = scope.ServiceProvider.GetRequiredService<IClinicService>();

            var veterinarians = await clinicService.GetVeterinariansAsync();

            return ToJson(new
            {
                success = true,
                veterinarianCount = veterinarians.Count,
                veterinarians = veterinarians.Select(v => new
                {
                    id = v.Id,
                    fullName = v.FullName,
                    specialty = v.Specialty,
                    services = v.Services
                        .OrderBy(s => s.Name)
                        .Select(s => new
                        {
                            id = s.Id,
                            name = s.Name,
                            durationMinutes = s.DurationMinutes,
                            price = s.Price
                        }),
                    weeklySchedule = v.Availabilities
                        .OrderBy(a => a.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)a.DayOfWeek)
                        .ThenBy(a => a.StartTime)
                        .Select(a => new
                        {
                            dayOfWeek = a.DayOfWeek.ToString(),
                            dayNameTr = GetTurkishDayName(a.DayOfWeek),
                            startTime = a.StartTime.ToString("HH:mm"),
                            endTime = a.EndTime.ToString("HH:mm")
                        })
                })
            });
        }
        catch (Exception ex)
        {
            return ToErrorJson($"Veteriner listesi alınırken bir hata oluştu: {ex.Message}");
        }
    }

    [McpServerTool(Name = "GetAvailableAppointmentSlots", ReadOnly = true)]
    [Description("Belirtilen veteriner hekim, hizmet ve tarih (yyyy-MM-dd) için hekimin çalışma saatlerine ve mevcut randevularına göre uygun randevu saat dilimlerini döndürür.")]
    public async Task<string> GetAvailableAppointmentSlots(
        [Description("Veteriner hekimin tekil kimlik numarası (Id). GetVeterinarians aracı ile öğrenilebilir.")] int veterinarianId,
        [Description("Alınmak istenen hizmetin tekil kimlik numarası (Id). GetClinicInfoAndServices aracı ile öğrenilebilir.")] int serviceId,
        [Description("Sorgulanacak randevu tarihi ('yyyy-MM-dd' formatında, örn: 2026-12-15).")] string date)
    {
        try
        {
            if (veterinarianId <= 0)
            {
                return ToErrorJson("Geçersiz 'veterinarianId'. Lütfen pozitif bir veteriner Id değeri giriniz.");
            }

            if (serviceId <= 0)
            {
                return ToErrorJson("Geçersiz 'serviceId'. Lütfen pozitif bir hizmet Id değeri giriniz.");
            }

            if (!TryParseIsoDate(date, out var parsedDate))
            {
                return ToErrorJson("Geçersiz tarih formatı. Lütfen tarihi 'yyyy-MM-dd' formatında giriniz (örn: 2026-12-15).");
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var clinicService = scope.ServiceProvider.GetRequiredService<IClinicService>();
            var appointmentService = scope.ServiceProvider.GetRequiredService<IAppointmentService>();

            var veterinarian = await clinicService.GetVeterinarianByIdAsync(veterinarianId);
            if (veterinarian is null)
            {
                return ToErrorJson($"Id={veterinarianId} olan veteriner hekim bulunamadı.");
            }

            var service = await clinicService.GetServiceByIdAsync(serviceId);
            if (service is null)
            {
                return ToErrorJson($"Id={serviceId} olan hizmet bulunamadı.");
            }

            var providesService = veterinarian.Services.Any(s => s.Id == serviceId);
            if (!providesService)
            {
                return ToErrorJson(
                    $"{veterinarian.FullName} adlı veteriner hekim '{service.Name}' hizmetini vermemektedir.");
            }

            var allSlots = await appointmentService.GetAvailableSlotsAsync(veterinarianId, serviceId, parsedDate);
            var availableSlots = allSlots
                .Where(s => s.IsAvailable)
                .Select(s => new
                {
                    startTime = s.StartTime.ToString("HH:mm"),
                    endTime = s.EndTime.ToString("HH:mm")
                })
                .ToList();

            return ToJson(new
            {
                success = true,
                date = parsedDate.ToString("yyyy-MM-dd"),
                dayNameTr = GetTurkishDayName(parsedDate.DayOfWeek),
                veterinarian = new
                {
                    id = veterinarian.Id,
                    fullName = veterinarian.FullName,
                    specialty = veterinarian.Specialty
                },
                service = new
                {
                    id = service.Id,
                    name = service.Name,
                    durationMinutes = service.DurationMinutes,
                    price = service.Price
                },
                totalSlotCount = allSlots.Count,
                availableSlotCount = availableSlots.Count,
                message = allSlots.Count == 0
                    ? "Seçilen tarihte veteriner hekimin çalışma saati bulunmamaktadır."
                    : availableSlots.Count == 0
                        ? "Seçilen tarihteki tüm saat dilimleri dolu veya geçmiş durumdadır."
                        : $"{availableSlots.Count} adet uygun saat dilimi bulundu.",
                availableSlots,
                allSlots = allSlots.Select(s => new
                {
                    startTime = s.StartTime.ToString("HH:mm"),
                    endTime = s.EndTime.ToString("HH:mm"),
                    isAvailable = s.IsAvailable
                })
            });
        }
        catch (Exception ex)
        {
            return ToErrorJson($"Uygun randevu saatleri hesaplanırken bir hata oluştu: {ex.Message}");
        }
    }

    [McpServerTool(Name = "GetAppointmentsByDate", ReadOnly = true)]
    [Description("Verilen tarihteki ('yyyy-MM-dd') randevu özetlerini (evcil hayvan, hayvan sahibi, veteriner hekim, hizmet, saat aralığı ve durum) döndürür. İsteğe bağlı olarak veteriner Id'sine göre filtrelenebilir.")]
    public async Task<string> GetAppointmentsByDate(
        [Description("Randevuların sorgulanacağı tarih ('yyyy-MM-dd' formatında, örn: 2026-12-15).")] string date,
        [Description("İsteğe bağlı veteriner hekim kimlik numarası (Id). Belirtilirse yalnızca bu hekimin randevuları listelenir.")] int? veterinarianId = null)
    {
        try
        {
            if (!TryParseIsoDate(date, out var parsedDate))
            {
                return ToErrorJson("Geçersiz tarih formatı. Lütfen tarihi 'yyyy-MM-dd' formatında giriniz (örn: 2026-12-15).");
            }

            await using var scope = scopeFactory.CreateAsyncScope();
            var clinicService = scope.ServiceProvider.GetRequiredService<IClinicService>();
            var appointmentService = scope.ServiceProvider.GetRequiredService<IAppointmentService>();

            if (veterinarianId.HasValue)
            {
                if (veterinarianId.Value <= 0)
                {
                    return ToErrorJson("Geçersiz 'veterinarianId'. Lütfen pozitif bir veteriner Id değeri giriniz.");
                }

                var veterinarian = await clinicService.GetVeterinarianByIdAsync(veterinarianId.Value);
                if (veterinarian is null)
                {
                    return ToErrorJson($"Id={veterinarianId.Value} olan veteriner hekim bulunamadı.");
                }
            }

            var sourceAppointments = veterinarianId.HasValue
                ? await appointmentService.GetAppointmentsByVeterinarianAsync(veterinarianId.Value)
                : await appointmentService.GetAllAppointmentsAsync();

            var filtered = sourceAppointments
                .Where(a => DateOnly.FromDateTime(a.AppointmentDateTime) == parsedDate)
                .OrderBy(a => a.AppointmentDateTime)
                .ToList();

            return ToJson(new
            {
                success = true,
                date = parsedDate.ToString("yyyy-MM-dd"),
                dayNameTr = GetTurkishDayName(parsedDate.DayOfWeek),
                veterinarianIdFilter = veterinarianId,
                appointmentCount = filtered.Count,
                appointments = filtered.Select(a => new
                {
                    id = a.Id,
                    petName = a.PetName,
                    ownerName = a.OwnerName,
                    veterinarianName = a.VeterinarianName,
                    serviceName = a.ServiceName,
                    startTime = a.AppointmentDateTime.ToString("HH:mm"),
                    endTime = a.AppointmentDateTime.AddMinutes(a.DurationMinutes).ToString("HH:mm"),
                    durationMinutes = a.DurationMinutes,
                    price = a.Price,
                    status = a.Status.ToString(),
                    statusTr = GetTurkishStatusName(a.Status),
                    examinationNote = a.ExaminationNote
                })
            });
        }
        catch (Exception ex)
        {
            return ToErrorJson($"Tarihe göre randevular sorgulanırken bir hata oluştu: {ex.Message}");
        }
    }

    [McpServerTool(Name = "GetPetVaccinationSummary", ReadOnly = true)]
    [Description("Girilen evcil hayvan adına göre kayıtlı hayvanları, yapılan aşı geçmişini ve yaklaşan veya gecikmiş bir sonraki doz tarihlerini özetler.")]
    public async Task<string> GetPetVaccinationSummary(
        [Description("Aşı geçmişi sorgulanacak evcil hayvanın adı (örn: Pamuk).")] string petName)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(petName))
            {
                return ToErrorJson("Lütfen sorgulanacak evcil hayvanın adını giriniz.");
            }

            var searchName = petName.Trim();
            var normalizedSearch = searchName.ToLower(TurkishCulture);
            var today = DateOnly.FromDateTime(DateTime.Today);

            await using var scope = scopeFactory.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var allPets = await dbContext.Pets
                .AsNoTracking()
                .Include(p => p.Owner)
                .Include(p => p.VaccinationRecords)
                .OrderBy(p => p.Name)
                .ToListAsync();

            var matchedPets = allPets
                .Where(p => string.Equals(p.Name.ToLower(TurkishCulture), normalizedSearch, StringComparison.Ordinal))
                .ToList();

            if (matchedPets.Count == 0)
            {
                matchedPets = allPets
                    .Where(p => p.Name.ToLower(TurkishCulture).Contains(normalizedSearch, StringComparison.Ordinal))
                    .ToList();
            }

            if (matchedPets.Count == 0)
            {
                return ToJson(new
                {
                    success = false,
                    message = $"'{searchName}' adına sahip kayıtlı bir evcil hayvan bulunamadı."
                });
            }

            return ToJson(new
            {
                success = true,
                query = searchName,
                referenceDate = today.ToString("yyyy-MM-dd"),
                matchedPetCount = matchedPets.Count,
                pets = matchedPets.Select(pet =>
                {
                    var orderedRecords = pet.VaccinationRecords
                        .OrderByDescending(v => v.AdministeredDate)
                        .ToList();

                    var overdueRecords = orderedRecords
                        .Where(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value < today)
                        .ToList();

                    var upcomingRecords = orderedRecords
                        .Where(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value >= today && v.NextDoseDate.Value <= today.AddDays(30))
                        .ToList();

                    return new
                    {
                        petId = pet.Id,
                        name = pet.Name,
                        species = pet.Species,
                        breed = pet.Breed,
                        birthDate = pet.BirthDate.ToString("yyyy-MM-dd"),
                        weightKg = pet.WeightKg,
                        ownerName = pet.Owner?.FullName ?? string.Empty,
                        summary = new
                        {
                            totalVaccinations = orderedRecords.Count,
                            overdueCount = overdueRecords.Count,
                            upcomingWithin30DaysCount = upcomingRecords.Count
                        },
                        vaccinations = orderedRecords.Select(v =>
                        {
                            int? daysUntilNextDose = v.NextDoseDate.HasValue
                                ? v.NextDoseDate.Value.DayNumber - today.DayNumber
                                : null;

                            var doseStatus = !v.NextDoseDate.HasValue
                                ? "Planlanmadı"
                                : v.NextDoseDate.Value < today
                                    ? "Gecikmiş"
                                    : v.NextDoseDate.Value <= today.AddDays(30)
                                        ? "Yaklaşıyor"
                                        : "Güncel";

                            return new
                            {
                                id = v.Id,
                                vaccineName = v.VaccineName,
                                administeredDate = v.AdministeredDate.ToString("yyyy-MM-dd"),
                                nextDoseDate = v.NextDoseDate?.ToString("yyyy-MM-dd"),
                                doseStatus,
                                daysUntilNextDose,
                                notes = v.Notes
                            };
                        })
                    };
                })
            });
        }
        catch (Exception ex)
        {
            return ToErrorJson($"Evcil hayvan aşı özeti alınırken bir hata oluştu: {ex.Message}");
        }
    }

    private static bool TryParseIsoDate(string? input, out DateOnly parsedDate)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            parsedDate = default;
            return false;
        }

        return DateOnly.TryParseExact(
            input.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsedDate);
    }

    private static string GetTurkishDayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        DayOfWeek.Sunday => "Pazar",
        _ => day.ToString()
    };

    private static string GetTurkishStatusName(AppointmentStatus status) => status switch
    {
        AppointmentStatus.Pending => "Beklemede",
        AppointmentStatus.Approved => "Onaylandı",
        AppointmentStatus.Completed => "Tamamlandı",
        AppointmentStatus.Rejected => "Reddedildi",
        _ => status.ToString()
    };

    private static string ToJson(object value) =>
        JsonSerializer.Serialize(value, JsonOptions);

    private static string ToErrorJson(string errorMessage) =>
        JsonSerializer.Serialize(new
        {
            success = false,
            error = errorMessage
        }, JsonOptions);
}
