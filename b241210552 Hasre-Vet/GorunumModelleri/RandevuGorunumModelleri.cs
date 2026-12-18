using System.ComponentModel.DataAnnotations;

namespace HasreVet.GorunumModelleri;

// Süre, ücret, bitiş zamanı ve durum formdan alınmaz; sunucu hesaplar.
public class RandevuFormModeli
{
    [Range(0, int.MaxValue, ErrorMessage = "Geçerli bir randevu seçiniz.")]
    public int Id { get; set; }

    [Display(Name = "Evcil Hayvan")]
    [Required(ErrorMessage = "Evcil hayvan seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    public int EvcilHayvanId { get; set; }

    [Display(Name = "Hizmet")]
    [Required(ErrorMessage = "Hizmet seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    public int KlinikHizmetiId { get; set; }

    [Display(Name = "Veteriner")]
    [Required(ErrorMessage = "Veteriner seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    public int VeterinerId { get; set; }

    [Display(Name = "Tarih")]
    [Required(ErrorMessage = "Tarih zorunludur.")]
    [DataType(DataType.Date)]
    [GecmisOlmayanTarih]
    public DateOnly? Tarih { get; set; }

    [Display(Name = "Saat")]
    [Required(ErrorMessage = "Saat seçiniz.")]
    public TimeOnly? Saat { get; set; }
}

// Muayene notu formu: veteriner ve zaman bilgisi oturumdan/randevudan gelir.
public class MuayeneNotuFormModeli
{
    [Range(1, int.MaxValue, ErrorMessage = "Randevu seçiniz.")]
    public int RandevuId { get; set; }

    [Display(Name = "Muayene Notu")]
    [Required(ErrorMessage = "Muayene notu zorunludur.")]
    [StringLength(4000, ErrorMessage = "Muayene notu en fazla {1} karakter olabilir.")]
    [RegularExpression(@"[\s\S]*\S[\s\S]*", ErrorMessage = "Muayene notu zorunludur.")]
    public string NotMetni { get; set; } = string.Empty;
}

// Formdaki açılır listeler.
public class RandevuFormSecenekleri
{
    public List<SecenekOgesi> EvcilHayvanlar { get; set; } = [];
    public List<SecenekOgesi> Hizmetler { get; set; } = [];
    public List<SecenekOgesi> Veterinerler { get; set; } = [];
    public List<string> Saatler { get; set; } = [];
}
