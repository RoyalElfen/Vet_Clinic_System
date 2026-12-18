using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Üye yalnızca kendi hayvanlarını yönetir; aşıları sadece okur.
[AdresAdi("Member")]
[Authorize(Roles = Roller.Uye)]
public class UyeController(EvcilHayvanServisi evcilHayvanlar, AsiServisi asiKayitlari, RandevuServisi randevuServisi) : Controller
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele() => View(await evcilHayvanlar.HayvanlarimiGetirAsync());

    [ActionName("Details")]
    public async Task<IActionResult> Detay([ModelBinder(Name = "id")] int id)
    {
        var evcilHayvan = await evcilHayvanlar.HayvanimiGetirAsync(id);
        var takvim = evcilHayvan is null ? null : await asiKayitlari.TakvimiGetirAsync(id);
        return evcilHayvan is null || takvim is null
            ? NotFound()
            : View(new EvcilHayvanDetayGorunumModeli
            {
                EvcilHayvan = evcilHayvan,
                AsiKayitlari = takvim,
                Gecmis = await randevuServisi.HayvanGecmisiniGetirAsync(id)
            });
    }

    [ActionName("Create")]
    public IActionResult Ekle() => View("PetForm", new EvcilHayvanFormModeli());

    [ActionName("Edit")]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await evcilHayvanlar.FormGetirAsync(id);
        return model is null ? NotFound() : View("PetForm", model);
    }

    // Id 0 ise yeni kayıt, değilse güncelleme yapılır.
    [ActionName("Save")]
    [HttpPost]
    public async Task<IActionResult> Kaydet(EvcilHayvanFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await evcilHayvanlar.KaydetAsync(model);
            if (hata is null)
            {
                TempData["Success"] = "Evcil hayvan kaydedildi.";
                return RedirectToAction("Index");
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        return View("PetForm", model);
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "id")] int id)
    {
        var hata = await evcilHayvanlar.SilAsync(id);
        TempData[hata is null ? "Success" : "Error"] = hata ?? "Evcil hayvan silindi.";
        return RedirectToAction("Index");
    }
}
