using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("AdminClinic")]
public class YoneticiKlinikController(KlinikServisi klinikServisi) : YoneticiTemelController
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele() => View(await klinikServisi.AyarlariGetirAsync());

    [ActionName("Index")]
    [HttpPost]
    public async Task<IActionResult> Listele(KlinikAyarlariFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await klinikServisi.AyarlariKaydetAsync(model);
            if (hata is null)
            {
                return SonucuBildir(null, "Klinik ayarları güncellendi.");
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        return View(model);
    }
}
