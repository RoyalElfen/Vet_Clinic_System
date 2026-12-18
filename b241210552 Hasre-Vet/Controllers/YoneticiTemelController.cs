using HasreVet.Modeller;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Bütün yönetim ekranları yalnızca Admin rolüne açıktır.
[Authorize(Roles = Roller.Yonetici)]
public abstract class YoneticiTemelController : Controller
{
    // Silme gibi işlemlerden sonra sonucu mesaj olarak gösterip listeye döner.
    protected IActionResult SonucuBildir(string? hata, string basarili, string islem = "Index", object? yonlendirmeDegerleri = null)
    {
        TempData[hata is null ? "Success" : "Error"] = hata ?? basarili;
        return RedirectToAction(islem, yonlendirmeDegerleri);
    }
}
