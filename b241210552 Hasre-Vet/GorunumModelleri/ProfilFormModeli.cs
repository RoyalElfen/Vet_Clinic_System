using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

public class ProfilFormModeli
{
    [Display(Name = "Ad")]
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Soyad")]
    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = string.Empty;

    [Display(Name = "Telefon")]
    [Required(ErrorMessage = "Telefon zorunludur.")]
    [RegularExpression(DogrulamaKurallari.TelefonDeseni, ErrorMessage = DogrulamaKurallari.TelefonMesaji)]
    public string TelefonNumarasi { get; set; } = string.Empty;
}
