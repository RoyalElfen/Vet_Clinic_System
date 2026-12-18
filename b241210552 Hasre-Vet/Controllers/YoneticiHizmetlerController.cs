using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("AdminServices")]
public class YoneticiHizmetlerController(HizmetKatalogServisi hizmetKatalogServisi) : YoneticiTemelController
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele([ModelBinder(Name = "q")] string? arama, [ModelBinder(Name = "page")] int sayfa = 1) => View(await hizmetKatalogServisi.SayfaGetirAsync(arama, sayfa));

    [ActionName("Create")]
    public IActionResult Ekle() => View("Form", new HizmetFormModeli());

    [ActionName("Edit")]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await hizmetKatalogServisi.FormGetirAsync(id);
        return model is null ? NotFound() : View("Form", model);
    }

    // Id 0 ise yeni kayıt, değilse güncelleme yapılır.
    [ActionName("Save")]
    [HttpPost]
    public async Task<IActionResult> Kaydet(HizmetFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await hizmetKatalogServisi.KaydetAsync(model);
            if (hata is null)
            {
                return SonucuBildir(null, "Hizmet kaydedildi.");
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        return View("Form", model);
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "id")] int id) => SonucuBildir(await hizmetKatalogServisi.SilAsync(id), "Hizmet silindi.");
}
