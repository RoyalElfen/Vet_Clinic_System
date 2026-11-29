using System.ComponentModel.DataAnnotations;

namespace VetClinicSystem.Models;

public class Clinic
{
    public int Id { get; set; }

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(300)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [Required]
    public TimeOnly OpeningTime { get; set; }

    [Required]
    public TimeOnly ClosingTime { get; set; }

    public ICollection<Service> Services { get; set; } = [];

    public ICollection<Veterinarian> Veterinarians { get; set; } = [];
}
