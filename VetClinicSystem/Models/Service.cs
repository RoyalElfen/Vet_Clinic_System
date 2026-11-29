using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetClinicSystem.Models;

public class Service
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    [Range(1, 480)]
    public int DurationMinutes { get; set; }

    [Required]
    [Range(0.0, 1000000.0)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    [Required]
    public int ClinicId { get; set; }

    [ForeignKey(nameof(ClinicId))]
    public Clinic? Clinic { get; set; }

    public ICollection<Veterinarian> Veterinarians { get; set; } = [];

    public ICollection<Appointment> Appointments { get; set; } = [];
}
