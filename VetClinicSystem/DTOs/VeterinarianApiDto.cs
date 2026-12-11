namespace VetClinicSystem.DTOs;

public class VeterinarianApiDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public List<VeterinarianServiceApiDto> Services { get; set; } = new List<VeterinarianServiceApiDto>();
    public List<VeterinarianAvailabilityApiDto> Availabilities { get; set; } = new List<VeterinarianAvailabilityApiDto>();
}

public class VeterinarianServiceApiDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public decimal Price { get; set; }
}

public class VeterinarianAvailabilityApiDto
{
    public string DayOfWeek { get; set; } = string.Empty;
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
}
