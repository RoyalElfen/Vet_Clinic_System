namespace VetClinicSystem.DTOs;

public class AvailableVetApiDto
{
    public int VeterinarianId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public List<AvailableSlotApiDto> AvailableSlots { get; set; } = new List<AvailableSlotApiDto>();
}

public class AvailableSlotApiDto
{
    public string StartTime { get; set; } = string.Empty;
    public string EndTime { get; set; } = string.Empty;
}
