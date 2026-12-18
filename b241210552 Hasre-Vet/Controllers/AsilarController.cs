using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Vaccinations")]
[Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner)]
public class AsilarController(AsiServisi asiKayitlari, RandevuServisi randevuServisi) : Controller
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele() => View(await asiKayitlari.HastalariGetirAsync());

    [ActionName("Details")]
    public async Task<IActionResult> Detay([ModelBinder(Name = "id")] int id)
    {
        var evcilHayvan = await asiKayitlari.HastayiGetirAsync(id);
        if (evcilHayvan is null) return NotFound();
        var takvim = await asiKayitlari.TakvimiGetirAsync(id);
        return takvim is null ? NotFound() : View(new EvcilHayvanDetayGorunumModeli
        {
            EvcilHayvan = evcilHayvan,
            AsiKayitlari = takvim,
            Gecmis = await randevuServisi.HayvanGecmisiniGetirAsync(id)
        });
    }

    [ActionName("Create")]
    public async Task<IActionResult> Ekle([ModelBinder(Name = "petId")] int evcilHayvanId)
    {
        if (await asiKayitlari.HastayiGetirAsync(evcilHayvanId) is null) return NotFound();
        return View("Form", new AsiKaydiFormModeli
        {
            EvcilHayvanId = evcilHayvanId, UygulamaTarihi = DateOnly.FromDateTime(DateTime.Today)
        });
    }

    [ActionName("Edit")]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await asiKayitlari.FormGetirAsync(id);
        return model is null ? NotFound() : View("Form", model);
    }

    [ActionName("Save")]
    [HttpPost]
    public async Task<IActionResult> Kaydet(AsiKaydiFormModeli model)
    {
        if (await asiKayitlari.HastayiGetirAsync(model.EvcilHayvanId) is null) return NotFound();
        if (ModelState.IsValid)
        {
            var hata = await asiKayitlari.KaydetAsync(model);
            if (hata is null)
            {
                TempData["Success"] = "Aşı kaydedildi.";
                return RedirectToAction("Details", new { id = model.EvcilHayvanId });
            }
            ModelState.AddModelError(string.Empty, hata);
        }
        return View("Form", model);
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "id")] int id)
    {
        var model = await asiKayitlari.FormGetirAsync(id);
        if (model is null) return NotFound();
        var hata = await asiKayitlari.SilAsync(id);
        TempData[hata is null ? "Success" : "Error"] = hata ?? "Aşı silindi.";
        return RedirectToAction("Details", new { id = model.EvcilHayvanId });
    }
}
