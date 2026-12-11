namespace VetClinicSystem.DTOs;

public class PetVaccinationReportDto
{
    public int PetId { get; set; }
    public string PetName { get; set; } = string.Empty;
    public string Species { get; set; } = string.Empty;
    public string Breed { get; set; } = string.Empty;
    public List<VaccinationItemApiDto> PastVaccinations { get; set; } = new List<VaccinationItemApiDto>();
    public List<VaccinationItemApiDto> UpcomingVaccinations { get; set; } = new List<VaccinationItemApiDto>();
}

public class VaccinationItemApiDto
{
    public int Id { get; set; }
    public string VaccineName { get; set; } = string.Empty;
    public string AdministeredDate { get; set; } = string.Empty;
    public string? NextDoseDate { get; set; }
    public int? DaysUntilNextDose { get; set; }
    public string StatusText { get; set; } = string.Empty;
    public string? Notes { get; set; }
}
