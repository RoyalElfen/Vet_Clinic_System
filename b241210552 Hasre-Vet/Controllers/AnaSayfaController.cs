using System.Diagnostics;
using HasreVet.Modeller;
using HasreVet.Servisler;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Home")]
public class AnaSayfaController(KlinikServisi klinikServisi) : Controller
{
    [ActionName("Index")]
    public async Task<IActionResult> AnaSayfa() => View(await klinikServisi.AnaSayfaGetirAsync());

    // Giriş yapmamış kullanıcı giriş ekranına, giriş yapan kendi paneline gider.
    [ActionName("BookAppointment")]
    [Authorize]
    public IActionResult RandevuAl() =>
        User.IsInRole(Roller.Veteriner)
            ? RedirectToAction("Index", "Appointments")
            : RedirectToAction("Create", "Appointments");

    // Yalnızca 404 için sayfa üretilir; diğer durum kodları olduğu gibi kalır.
    [ActionName("Status")]
    [IgnoreAntiforgeryToken]
    public IActionResult DurumSayfasi([ModelBinder(Name = "code")] int kod)
    {
        if (kod != StatusCodes.Status404NotFound) return StatusCode(kod);
        Response.StatusCode = kod;
        return View("NotFound");
    }

    [ActionName("Error")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Hata() =>
        View(new HataGorunumModeli { IstekKimligi = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
