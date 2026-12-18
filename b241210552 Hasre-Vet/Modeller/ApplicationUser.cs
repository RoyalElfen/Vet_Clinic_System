using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace HasreVet.Modeller;

public class ApplicationUser : IdentityUser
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
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    public override string? PhoneNumber { get; set; }

    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = [];
}
