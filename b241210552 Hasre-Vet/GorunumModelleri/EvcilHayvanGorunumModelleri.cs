using System.ComponentModel.DataAnnotations;
using HasreVet.Modeller;

namespace HasreVet.GorunumModelleri;

// Sahip bilgisi formda yoktur; her zaman oturumdaki kullanıcıdır.
public class EvcilHayvanFormModeli
{
    public int Id { get; set; }

    [Display(Name = "İsim")]
    [Required(ErrorMessage = "İsim zorunludur.")]
    [StringLength(50, ErrorMessage = "İsim en fazla {1} karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "İsim zorunludur.")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Tür")]
    [Required(ErrorMessage = "Tür zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür en fazla {1} karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Tür zorunludur.")]
    public string Tur { get; set; } = string.Empty;

    [Display(Name = "Irk")]
    [StringLength(50, ErrorMessage = "Irk en fazla {1} karakter olabilir.")]
    public string? Irk { get; set; }

    [Display(Name = "Doğum Tarihi")]
    [DataType(DataType.Date)]
    [GelecekOlmayanTarih]
    public DateOnly? DogumTarihi { get; set; }

    [Display(Name = "Kilo (kg)")]
    [Range(typeof(decimal), "0.01", "1000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Kilo {1} ile {2} arasında olmalıdır.")]
    public decimal? Agirlik { get; set; }

}

public class AsiKaydiFormModeli
{
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Evcil hayvan seçiniz.")]
    public int EvcilHayvanId { get; set; }

    [Display(Name = "Aşı Adı")]
    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla {1} karakter olabilir.")]
    [RegularExpression(@".*\S.*", ErrorMessage = "Aşı adı zorunludur.")]
    public string AsiAdi { get; set; } = string.Empty;

    [Display(Name = "Uygulama Tarihi")]
    [Required(ErrorMessage = "Uygulama tarihi zorunludur.")]
    [DataType(DataType.Date)]
    [GelecekOlmayanTarih]
    public DateOnly? UygulamaTarihi { get; set; }

    [Display(Name = "Sonraki Doz Tarihi")]
    [DataType(DataType.Date)]
    [TarihSonrasi(nameof(UygulamaTarihi), ErrorMessage = "Sonraki doz tarihi uygulama tarihinden sonra olmalıdır.")]
    public DateOnly? SonrakiDozTarihi { get; set; }

}

// Detay ekranı: geçmiş uygulamalar ve yaklaşan dozlar.
public class AsiTakvimiGorunumModeli
{
    public List<AsiKaydi> Gecmis { get; set; } = [];
    public List<AsiKaydi> Yaklasanlar { get; set; } = [];
}

public class EvcilHayvanDetayGorunumModeli
{
    public EvcilHayvan EvcilHayvan { get; set; } = null!;
    public AsiTakvimiGorunumModeli AsiKayitlari { get; set; } = new();
    // Tamamlanmış randevular ve muayene notları (yeniden eskiye).
    public List<Randevu> Gecmis { get; set; } = [];
}
