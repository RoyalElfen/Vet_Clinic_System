using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

public class SifreDegistirmeFormModeli
{
    [Display(Name = "Mevcut Şifre")]
    [Required(ErrorMessage = "Mevcut şifre zorunludur.")]
    [DataType(DataType.Password)]
    public string MevcutSifre { get; set; } = string.Empty;

    [Display(Name = "Yeni Şifre")]
    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [RegularExpression(DogrulamaKurallari.SifreDeseni, ErrorMessage = DogrulamaKurallari.SifreMesaji)]
    [DataType(DataType.Password)]
    public string YeniSifre { get; set; } = string.Empty;

    [Display(Name = "Yeni Şifre Tekrar")]
    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [Compare(nameof(YeniSifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    public string SifreTekrari { get; set; } = string.Empty;
}
