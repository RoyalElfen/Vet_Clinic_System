using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

// Ad ve soyad bilgisi User üzerinden alınır.
public class Veteriner
{
    public int Id { get; set; }

    [Display(Name = "Kullanıcı")]
    [Required(ErrorMessage = "Kullanıcı seçiniz.")]
    public string KullaniciId { get; set; } = string.Empty;
    public ApplicationUser? Kullanici { get; set; }

    [Display(Name = "Fotoğraf")]
    [StringLength(200, ErrorMessage = "Fotoğraf yolu en fazla {1} karakter olabilir.")]
    public string? FotografYolu { get; set; }

    public ICollection<Uzmanlik> Uzmanliklar { get; set; } = [];
    public ICollection<VeterinerHizmeti> VeterinerHizmetleri { get; set; } = [];
    public ICollection<VeterinerMusaitligi> Musaitlikler { get; set; } = [];
    public ICollection<Randevu> Randevular { get; set; } = [];
}
