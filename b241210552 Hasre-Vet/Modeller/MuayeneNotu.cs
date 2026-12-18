using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class MuayeneNotu
{
    public int Id { get; set; }

    [Display(Name = "Randevu")]
    [Range(1, int.MaxValue, ErrorMessage = "Randevu seçiniz.")]
    public int RandevuId { get; set; }
    public Randevu? Randevu { get; set; }

    [Display(Name = "Muayene Notu")]
    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(4000, ErrorMessage = "Muayene notu en fazla {1} karakter olabilir.")]
    public string NotMetni { get; set; } = string.Empty;

    [Display(Name = "Oluşturulma Tarihi")]
    public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
}
