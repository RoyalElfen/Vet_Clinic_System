using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetClinicSystem.Models;

public class Pet
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Species { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string Breed { get; set; } = string.Empty;

    [Required]
    public DateOnly BirthDate { get; set; }

    [Required]
    [Range(0.01, 1000.0)]
    public double WeightKg { get; set; }

    [StringLength(500)]
    public string? PhotoUrl { get; set; }

    [Required]
    public string OwnerId { get; set; } = string.Empty;

    [ForeignKey(nameof(OwnerId))]
    public ApplicationUser? Owner { get; set; }

    public ICollection<VaccinationRecord> VaccinationRecords { get; set; } = [];

    public ICollection<Appointment> Appointments { get; set; } = [];
}
