using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class VeterinerHizmeti
{
    [Display(Name = "Veteriner")]
    [Range(1, int.MaxValue, ErrorMessage = "Veteriner seçiniz.")]
    public int VeterinerId { get; set; }
    public Veteriner? Veteriner { get; set; }

    [Display(Name = "Hizmet")]
    [Range(1, int.MaxValue, ErrorMessage = "Hizmet seçiniz.")]
    public int KlinikHizmetiId { get; set; }
    public KlinikHizmeti? KlinikHizmeti { get; set; }
}
