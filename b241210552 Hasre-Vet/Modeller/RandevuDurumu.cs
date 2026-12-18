using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public enum RandevuDurumu
{
    [Display(Name = "Beklemede")] Beklemede,
    [Display(Name = "Onaylandı")] Onaylandi,
    [Display(Name = "Reddedildi")] Reddedildi,
    [Display(Name = "Tamamlandı")] Tamamlandi,
    [Display(Name = "İptal Edildi")] IptalEdildi
}
