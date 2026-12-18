using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

// Rol alanı bilerek yoktur; yeni kullanıcılar her zaman Üye olur.
public class KayitFormModeli : ProfilFormModeli
{
    [Display(Name = "E-posta")]
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi giriniz.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    public string Eposta { get; set; } = string.Empty;

    [Display(Name = "Şifre")]
    [Required(ErrorMessage = "Şifre zorunludur.")]
    [RegularExpression(DogrulamaKurallari.SifreDeseni, ErrorMessage = DogrulamaKurallari.SifreMesaji)]
    [DataType(DataType.Password)]
    public string Sifre { get; set; } = string.Empty;

    [Display(Name = "Şifre Tekrar")]
    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [Compare(nameof(Sifre), ErrorMessage = "Şifreler eşleşmiyor.")]
    [DataType(DataType.Password)]
    public string SifreTekrari { get; set; } = string.Empty;
}
