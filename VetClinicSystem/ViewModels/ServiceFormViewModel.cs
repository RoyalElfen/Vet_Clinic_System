using System.ComponentModel.DataAnnotations;

namespace VetClinicSystem.ViewModels;

public class ServiceFormViewModel
{
    public int Id { get; set; }

    public int ClinicId { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Hizmet Adı")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(1, 480, ErrorMessage = "Süre 1 ile 480 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (Dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(0.0, 1000000.0, ErrorMessage = "Ücret 0 ile 1.000.000 arasında olmalıdır.")]
    [Display(Name = "Ücret (₺)")]
    public decimal Price { get; set; }
}
