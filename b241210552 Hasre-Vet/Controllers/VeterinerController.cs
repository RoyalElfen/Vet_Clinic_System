using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Veterinarian")]
[Authorize(Roles = Roller.Veteriner)]
public class VeterinerController(RandevuServisi randevuServisi) : Controller
{
    // Tarih seçilmezse bugünden itibaren 14 gün gösterilir.
    [ActionName("Index")]
    public async Task<IActionResult> Listele([ModelBinder(Name = "date")] DateOnly? tarih = null)
    {
        var secilen = tarih ?? DateOnly.FromDateTime(DateTime.Today);
        if (!ModelState.IsValid || secilen > DateOnly.MaxValue.AddDays(-14))
            return BadRequest("Geçerli bir başlangıç tarihi seçiniz.");

        var baslangic = secilen.ToDateTime(TimeOnly.MinValue);
        return View(new VeterinerTakvimiGorunumModeli
        {
            Tarih = secilen,
            Randevular = await randevuServisi.TakvimGetirAsync(baslangic, baslangic.AddDays(14))
        });
    }
}
