using System.ComponentModel.DataAnnotations;

namespace HasreVet.Modeller;

public class Uzmanlik
{
    public int Id { get; set; }

    [Display(Name = "Uzmanlık Adı")]
    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık adı en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = string.Empty;

    public ICollection<Veteriner> Veterinerler { get; set; } = [];
}
