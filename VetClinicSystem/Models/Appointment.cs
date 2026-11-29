using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace VetClinicSystem.Models;

public class Appointment
{
    public int Id { get; set; }

    [Required]
    public int PetId { get; set; }

    [ForeignKey(nameof(PetId))]
    public Pet? Pet { get; set; }

    [Required]
    public int VeterinarianId { get; set; }

    [ForeignKey(nameof(VeterinarianId))]
    public Veterinarian? Veterinarian { get; set; }

    [Required]
    public int ServiceId { get; set; }

    [ForeignKey(nameof(ServiceId))]
    public Service? Service { get; set; }

    [Required]
    public DateTime AppointmentDateTime { get; set; }

    [Required]
    [Range(1, 480)]
    public int DurationMinutes { get; set; }

    [Required]
    [Range(0.0, 1000000.0)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal Price { get; set; }

    [Required]
    public AppointmentStatus Status { get; set; } = AppointmentStatus.Pending;

    [StringLength(2000)]
    public string? ExaminationNote { get; set; }
}
