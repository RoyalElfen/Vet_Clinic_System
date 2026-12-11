using System.ComponentModel;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using ModelContextProtocol.Server;
using VetClinicSystem.DTOs;
using VetClinicSystem.Models;
using VetClinicSystem.Services;

namespace VetClinicSystem.McpTools;

[McpServerToolType]
public class ClinicMcpTools
{
    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] SupportedDateTimeFormats = new[]
    {
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss"
    };

    private readonly IClinicService _clinicService;
    private readonly IAppointmentService _appointmentService;
    private readonly IPetService _petService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ClinicMcpTools(
        IClinicService clinicService,
        IAppointmentService appointmentService,
        IPetService petService,
        IHttpContextAccessor httpContextAccessor)
    {
        _clinicService = clinicService;
        _appointmentService = appointmentService;
        _petService = petService;
        _httpContextAccessor = httpContextAccessor;
    }

    [McpServerTool(Name = "GetClinicInfoAndServices", ReadOnly = true)]
    [Description("Veteriner kliniğinin genel bilgilerini (ad, adres, telefon, açılış ve kapanış saatleri) ve klinikte sunulan tüm hizmetlerin listesini (Id, ad, açıklama, süre ve ücret) döndürür.")]
    public async Task<string> GetClinicInfoAndServices()
    {
        if (!TryGetAuthenticatedUser(out _, out _, out var authError))
        {
            return authError;
        }

        var clinic = await _clinicService.GetClinicAsync();
        if (clinic == null)
        {
            return ToErrorJson("Kayıtlı klinik bilgisi bulunamadı.");
        }

        var services = await _clinicService.GetServicesAsync(clinic.Id);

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

    [McpServerTool(Name = "GetVeterinarians", ReadOnly = true)]
    [Description("Klinikte görev yapan tüm veteriner hekimleri; Id, ad soyad, uzmanlık alanı, verebildikleri hizmetler ve haftalık çalışma gün/saatleriyle birlikte listeler.")]
    public async Task<string> GetVeterinarians()
    {
        if (!TryGetAuthenticatedUser(out _, out _, out var authError))
        {
            return authError;
        }

        var veterinarians = await _clinicService.GetVeterinariansAsync();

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

    [McpServerTool(Name = "GetAvailableAppointmentSlots", ReadOnly = true)]
    [Description("Belirtilen veteriner hekim, hizmet ve tarih (yyyy-MM-dd) için hekimin çalışma saatlerine ve mevcut randevularına göre uygun randevu saat dilimlerini döndürür.")]
    public async Task<string> GetAvailableAppointmentSlots(
        [Description("Veteriner hekimin tekil kimlik numarası (Id). GetVeterinarians aracı ile öğrenilebilir.")] int veterinarianId,
        [Description("Alınmak istenen hizmetin tekil kimlik numarası (Id). GetClinicInfoAndServices aracı ile öğrenilebilir.")] int serviceId,
        [Description("Sorgulanacak randevu tarihi ('yyyy-MM-dd' formatında, örn: 2026-12-15).")] string date)
    {
        if (!TryGetAuthenticatedUser(out _, out _, out var authError))
        {
            return authError;
        }

        if (veterinarianId <= 0)
        {
            return ToErrorJson("Geçersiz 'veterinarianId'. Lütfen pozitif bir veteriner Id değeri giriniz.");
        }

        if (serviceId <= 0)
        {
            return ToErrorJson("Geçersiz 'serviceId'. Lütfen pozitif bir hizmet Id değeri giriniz.");
        }

        if (!TryParseIsoDate(date, out DateOnly parsedDate))
        {
            return ToErrorJson("Geçersiz tarih formatı. Lütfen tarihi 'yyyy-MM-dd' formatında giriniz (örn: 2026-12-15).");
        }

        var veterinarian = await _clinicService.GetVeterinarianByIdAsync(veterinarianId);
        if (veterinarian == null)
        {
            return ToErrorJson($"Id={veterinarianId} olan veteriner hekim bulunamadı.");
        }

        var service = await _clinicService.GetServiceByIdAsync(serviceId);
        if (service == null)
        {
            return ToErrorJson($"Id={serviceId} olan hizmet bulunamadı.");
        }

        var providesService = veterinarian.Services.Any(s => s.Id == serviceId);
        if (!providesService)
        {
            return ToErrorJson($"{veterinarian.FullName} adlı veteriner hekim '{service.Name}' hizmetini vermemektedir.");
        }

        var allSlots = await _appointmentService.GetAvailableSlotsAsync(veterinarianId, serviceId, parsedDate);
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
            availableSlots
        });
    }

    [McpServerTool(Name = "GetAppointmentsByDate", ReadOnly = true)]
    [Description("Verilen tarihteki ('yyyy-MM-dd') randevuları oturum açmış kullanıcının rolüne göre listeler (Müşteri yalnızca kendi randevularını, Veteriner kendi randevularını, Admin tüm randevuları görür).")]
    public async Task<string> GetAppointmentsByDate(
        [Description("Randevuların sorgulanacağı tarih ('yyyy-MM-dd' formatında, örn: 2026-12-15).")] string date,
        [Description("İsteğe bağlı veteriner hekim kimlik numarası (Id).")] int? veterinarianId = null)
    {
        if (!TryGetAuthenticatedUser(out var user, out var userId, out var authError))
        {
            return authError;
        }

        if (!TryParseIsoDate(date, out DateOnly parsedDate))
        {
            return ToErrorJson("Geçersiz tarih formatı. Lütfen tarihi 'yyyy-MM-dd' formatında giriniz (örn: 2026-12-15).");
        }

        if (veterinarianId.HasValue && veterinarianId.Value <= 0)
        {
            return ToErrorJson("Geçersiz 'veterinarianId'. Lütfen pozitif bir veteriner Id değeri giriniz.");
        }

        List<AppointmentSummaryDto> sourceAppointments;

        if (user.IsInRole("Admin"))
        {
            if (veterinarianId.HasValue)
            {
                var vet = await _clinicService.GetVeterinarianByIdAsync(veterinarianId.Value);
                if (vet == null)
                {
                    return ToErrorJson($"Id={veterinarianId.Value} olan veteriner hekim bulunamadı.");
                }
                sourceAppointments = await _appointmentService.GetAppointmentsByVeterinarianAsync(veterinarianId.Value);
            }
            else
            {
                sourceAppointments = await _appointmentService.GetAllAppointmentsAsync();
            }
        }
        else if (user.IsInRole("Veterinarian"))
        {
            var ownVet = await _clinicService.GetVeterinarianByUserIdAsync(userId);
            if (ownVet == null)
            {
                return ToErrorJson("Bu kullanıcıya bağlı veteriner hekim profili bulunamadı.");
            }

            if (veterinarianId.HasValue && veterinarianId.Value != ownVet.Id)
            {
                return ToErrorJson("Veteriner hekimler yalnızca kendilerine atanmış randevuları görüntüleyebilir.");
            }

            sourceAppointments = await _appointmentService.GetAppointmentsByVeterinarianAsync(ownVet.Id);
        }
        else
        {
            sourceAppointments = await _appointmentService.GetAppointmentsByOwnerAsync(userId);
            if (veterinarianId.HasValue)
            {
                sourceAppointments = sourceAppointments
                    .Where(a => a.VeterinarianId == veterinarianId.Value)
                    .ToList();
            }
        }

        var filtered = sourceAppointments
            .Where(a => DateOnly.FromDateTime(a.AppointmentDateTime) == parsedDate)
            .OrderBy(a => a.AppointmentDateTime)
            .ToList();

        return ToJson(new
        {
            success = true,
            date = parsedDate.ToString("yyyy-MM-dd"),
            dayNameTr = GetTurkishDayName(parsedDate.DayOfWeek),
            appointmentCount = filtered.Count,
            appointments = filtered.Select(a => new
            {
                id = a.Id,
                petId = a.PetId,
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

    [McpServerTool(Name = "GetPetVaccinationSummary", ReadOnly = true)]
    [Description("Girilen evcil hayvan adına göre yetkili kullanıcının erişebildiği hayvanları, yapılan aşı geçmişini ve yaklaşan/gecikmiş sonraki doz tarihlerini özetler (Müşteri yalnızca kendi hayvanlarını görebilir).")]
    public async Task<string> GetPetVaccinationSummary(
        [Description("Aşı geçmişi sorgulanacak evcil hayvanın adı (örn: Pamuk).")] string petName)
    {
        if (!TryGetAuthenticatedUser(out var user, out var userId, out var authError))
        {
            return authError;
        }

        if (string.IsNullOrWhiteSpace(petName))
        {
            return ToErrorJson("Lütfen sorgulanacak evcil hayvanın adını giriniz.");
        }

        var isStaff = user.IsInRole("Admin") || user.IsInRole("Veterinarian");
        var ownerIdFilter = isStaff ? null : userId;

        var matchedPets = await _petService.SearchPetsByNameAsync(petName, ownerIdFilter);
        if (matchedPets.Count == 0)
        {
            return ToJson(new
            {
                success = false,
                message = $"'{petName.Trim()}' adına sahip erişilebilir bir evcil hayvan kaydı bulunamadı."
            });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);

        return ToJson(new
        {
            success = true,
            query = petName.Trim(),
            referenceDate = today.ToString("yyyy-MM-dd"),
            matchedPetCount = matchedPets.Count,
            pets = matchedPets.Select(pet =>
            {
                var orderedRecords = pet.VaccinationRecords
                    .OrderByDescending(v => v.AdministeredDate)
                    .ToList();

                var overdueCount = orderedRecords
                    .Count(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value < today);

                var upcomingCount = orderedRecords
                    .Count(v => v.NextDoseDate.HasValue && v.NextDoseDate.Value >= today && v.NextDoseDate.Value <= today.AddDays(30));

                return new
                {
                    petId = pet.Id,
                    name = pet.Name,
                    species = pet.Species,
                    breed = pet.Breed,
                    birthDate = pet.BirthDate.ToString("yyyy-MM-dd"),
                    weightKg = pet.WeightKg,
                    ownerName = pet.Owner != null ? pet.Owner.FullName : string.Empty,
                    summary = new
                    {
                        totalVaccinations = orderedRecords.Count,
                        overdueCount,
                        upcomingWithin30DaysCount = upcomingCount
                    },
                    vaccinations = orderedRecords.Select(v =>
                    {
                        int? daysUntilNextDose = v.NextDoseDate.HasValue
                            ? v.NextDoseDate.Value.DayNumber - today.DayNumber
                            : null;

                        string doseStatus;
                        if (!v.NextDoseDate.HasValue)
                        {
                            doseStatus = "Planlanmadı";
                        }
                        else if (v.NextDoseDate.Value < today)
                        {
                            doseStatus = "Gecikmiş";
                        }
                        else if (v.NextDoseDate.Value <= today.AddDays(30))
                        {
                            doseStatus = "Yaklaşıyor";
                        }
                        else
                        {
                            doseStatus = "Güncel";
                        }

                        return new
                        {
                            id = v.Id,
                            vaccineName = v.VaccineName,
                            administeredDate = v.AdministeredDate.ToString("yyyy-MM-dd"),
                            nextDoseDate = v.NextDoseDate.HasValue ? v.NextDoseDate.Value.ToString("yyyy-MM-dd") : null,
                            doseStatus,
                            daysUntilNextDose,
                            notes = v.Notes
                        };
                    })
                };
            })
        });
    }

    [McpServerTool(Name = "CreateAppointment", ReadOnly = false)]
    [Description("Giriş yapmış müşteri adına kendi evcil hayvanı için 'Pending' (Beklemede) durumunda yeni bir veteriner randevusu oluşturur. Çakışma, çalışma saati dışı veya sahiplik hatası varsa nedenini açıklar.")]
    public async Task<string> CreateAppointment(
        [Description("Randevu alınacak evcil hayvanın kimlik numarası (Id). GetPetVaccinationSummary aracı ile öğrenilebilir.")] int petId,
        [Description("Seçilen veteriner hekimin kimlik numarası (Id). GetVeterinarians aracı ile öğrenilebilir.")] int veterinarianId,
        [Description("Alınacak hizmetin kimlik numarası (Id). GetClinicInfoAndServices aracı ile öğrenilebilir.")] int serviceId,
        [Description("Randevu başlangıç tarih ve saati ('yyyy-MM-dd HH:mm' formatında, örn: 2026-12-15 10:30).")] string dateTime)
    {
        if (!TryGetAuthenticatedUser(out var user, out var userId, out var authError))
        {
            return authError;
        }

        if (!user.IsInRole("Customer"))
        {
            return ToErrorJson("Randevu oluşturma işlemi yalnızca 'Customer' (Hasta Sahibi) rolündeki kullanıcılar tarafından yapılabilir.");
        }

        if (petId <= 0 || veterinarianId <= 0 || serviceId <= 0)
        {
            return ToErrorJson("petId, veterinarianId ve serviceId değerleri pozitif tam sayı olmalıdır.");
        }

        if (string.IsNullOrWhiteSpace(dateTime) ||
            !DateTime.TryParseExact(
                dateTime.Trim(),
                SupportedDateTimeFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out DateTime parsedDateTime))
        {
            return ToErrorJson("Geçersiz tarih/saat formatı. Lütfen 'yyyy-MM-dd HH:mm' formatında giriniz (örn: 2026-12-15 10:30).");
        }

        var dto = new CreateAppointmentDto
        {
            PetId = petId,
            VeterinarianId = veterinarianId,
            ServiceId = serviceId,
            AppointmentDateTime = parsedDateTime
        };

        var result = await _appointmentService.CreateAppointmentAsync(userId, dto);
        if (!result.Success || result.Data == null)
        {
            return ToErrorJson(result.Message);
        }

        return ToJson(new
        {
            success = true,
            message = result.Message,
            appointment = new
            {
                id = result.Data.Id,
                petId = result.Data.PetId,
                petName = result.Data.PetName,
                veterinarianName = result.Data.VeterinarianName,
                serviceName = result.Data.ServiceName,
                appointmentDateTime = result.Data.AppointmentDateTime.ToString("yyyy-MM-dd HH:mm"),
                durationMinutes = result.Data.DurationMinutes,
                price = result.Data.Price,
                status = result.Data.Status.ToString(),
                statusTr = GetTurkishStatusName(result.Data.Status)
            }
        });
    }

    private bool TryGetAuthenticatedUser(
        out ClaimsPrincipal user,
        out string userId,
        out string errorJson)
    {
        var httpUser = _httpContextAccessor.HttpContext?.User;
        var id = httpUser?.FindFirstValue(ClaimTypes.NameIdentifier);

        if (httpUser == null || httpUser.Identity == null || !httpUser.Identity.IsAuthenticated || string.IsNullOrWhiteSpace(id))
        {
            user = new ClaimsPrincipal();
            userId = string.Empty;
            errorJson = ToErrorJson("Bu aracı kullanmak için geçerli bir kullanıcı oturumu (Cookie veya HTTP Basic Auth) gereklidir.");
            return false;
        }

        user = httpUser;
        userId = id;
        errorJson = string.Empty;
        return true;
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

    private static string GetTurkishDayName(DayOfWeek day)
    {
        switch (day)
        {
            case DayOfWeek.Monday: return "Pazartesi";
            case DayOfWeek.Tuesday: return "Salı";
            case DayOfWeek.Wednesday: return "Çarşamba";
            case DayOfWeek.Thursday: return "Perşembe";
            case DayOfWeek.Friday: return "Cuma";
            case DayOfWeek.Saturday: return "Cumartesi";
            case DayOfWeek.Sunday: return "Pazar";
            default: return day.ToString();
        }
    }

    private static string GetTurkishStatusName(AppointmentStatus status)
    {
        switch (status)
        {
            case AppointmentStatus.Pending: return "Beklemede";
            case AppointmentStatus.Approved: return "Onaylandı";
            case AppointmentStatus.Completed: return "Tamamlandı";
            case AppointmentStatus.Rejected: return "Reddedildi";
            default: return status.ToString();
        }
    }

    private static string ToJson(object value)
    {
        return JsonSerializer.Serialize(value, JsonOptions);
    }

    private static string ToErrorJson(string errorMessage)
    {
        return JsonSerializer.Serialize(new
        {
            success = false,
            error = errorMessage
        }, JsonOptions);
    }
}
