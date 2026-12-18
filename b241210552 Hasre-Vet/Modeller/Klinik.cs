using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class Klinik
{
    public int Id { get; set; }

    [Display(Name = "Klinik Adı")]
    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Klinik adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Adres")]
    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    public string Adres { get; set; } = string.Empty;

    [Display(Name = "Telefon")]
    [Required(ErrorMessage = "Telefon zorunludur.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası giriniz.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    public string Telefon { get; set; } = string.Empty;

    public ICollection<KlinikCalismaSaati> CalismaSaatleri { get; set; } = [];
}
