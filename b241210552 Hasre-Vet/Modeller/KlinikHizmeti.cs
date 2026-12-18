using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class KlinikHizmeti
{
    public int Id { get; set; }

    [Display(Name = "Hizmet Adı")]
    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Açıklama")]
    [StringLength(500, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    public string? Aciklama { get; set; }

    [Display(Name = "Süre (dakika)")]
    [Range(5, 480, ErrorMessage = "Süre {1} ile {2} dakika arasında olmalıdır.")]
    public int SureDakika { get; set; }

    [Display(Name = "Ücret")]
    [Range(typeof(decimal), "0", "1000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ücret {1} ile {2} arasında olmalıdır.")]
    public decimal Ucret { get; set; }

    public ICollection<VeterinerHizmeti> VeterinerHizmetleri { get; set; } = [];
    public ICollection<Randevu> Randevular { get; set; } = [];
}
