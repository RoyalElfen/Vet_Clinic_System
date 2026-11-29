using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetClinicSystem.Models;

public class VaccinationRecord
{
    public int Id { get; set; }

    [Required]
    public int PetId { get; set; }

    [ForeignKey(nameof(PetId))]
    public Pet? Pet { get; set; }

    [Required]
    [StringLength(150)]
    public string VaccineName { get; set; } = string.Empty;

    [Required]
    public DateOnly AdministeredDate { get; set; }

    public DateOnly? NextDoseDate { get; set; }

    [StringLength(500)]
    public string? Notes { get; set; }
}
