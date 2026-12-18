using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("AdminSpecialties")]
public class YoneticiUzmanliklarController(UzmanlikServisi uzmanlikServisi) : YoneticiTemelController
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele([ModelBinder(Name = "q")] string? arama, [ModelBinder(Name = "page")] int sayfa = 1) => View(await uzmanlikServisi.SayfaGetirAsync(arama, sayfa));

    [ActionName("Create")]
    public IActionResult Ekle() => View("Form", new UzmanlikFormModeli());

    [ActionName("Edit")]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await uzmanlikServisi.FormGetirAsync(id);
        return model is null ? NotFound() : View("Form", model);
    }

    // Id 0 ise yeni kayıt, değilse güncelleme yapılır.
    [ActionName("Save")]
    [HttpPost]
    public async Task<IActionResult> Kaydet(UzmanlikFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await uzmanlikServisi.KaydetAsync(model);
            if (hata is null)
            {
                return SonucuBildir(null, "Uzmanlık kaydedildi.");
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        return View("Form", model);
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "id")] int id) => SonucuBildir(await uzmanlikServisi.SilAsync(id), "Uzmanlık silindi.");
}
