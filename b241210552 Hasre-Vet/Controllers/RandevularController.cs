using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Appointments")]
[Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner + "," + Roller.Uye)]
public class RandevularController(RandevuServisi randevuServisi) : Controller
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele() => View(await randevuServisi.ListeGetirAsync());

    [ActionName("Details")]
    public async Task<IActionResult> Detay([ModelBinder(Name = "id")] int id)
    {
        var randevu = await randevuServisi.GetirAsync(id);
        return randevu is null ? NotFound() : View(randevu);
    }

    [ActionName("Create")]
    [Authorize(Roles = Roller.Yonetici + "," + Roller.Uye)]
    public async Task<IActionResult> Ekle() => await FormuGoster(new RandevuFormModeli());

    [ActionName("Edit")]
    [Authorize(Roles = Roller.Yonetici + "," + Roller.Uye)]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await randevuServisi.FormGetirAsync(id);
        return model is null ? NotFound() : await FormuGoster(model);
    }

    [ActionName("Save")]
    [HttpPost]
    [Authorize(Roles = Roller.Yonetici + "," + Roller.Uye)]
    public async Task<IActionResult> Kaydet(RandevuFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await randevuServisi.KaydetAsync(model);
            if (hata is null)
            {
                TempData["Success"] = "Randevu kaydedildi.";
                return RedirectToAction("Details", new { id = model.Id });
            }
            ModelState.AddModelError(string.Empty, hata);
        }
        return await FormuGoster(model);
    }

    [ActionName("Approve")]
    [HttpPost, Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner)]
    public Task<IActionResult> Onayla([ModelBinder(Name = "id")] int id) => DurumuDegistir(id, randevuServisi.OnaylaAsync, "Randevu onaylandı.");

    [ActionName("Reject")]
    [HttpPost, Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner)]
    public Task<IActionResult> Reddet([ModelBinder(Name = "id")] int id) => DurumuDegistir(id, randevuServisi.ReddetAsync, "Randevu reddedildi.");

    [ActionName("Complete")]
    [HttpPost, Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner)]
    public Task<IActionResult> Tamamla([ModelBinder(Name = "id")] int id) => DurumuDegistir(id, randevuServisi.TamamlaAsync, "Randevu tamamlandı.");

    [ActionName("Cancel")]
    [HttpPost, Authorize(Roles = Roller.Yonetici + "," + Roller.Uye)]
    public Task<IActionResult> IptalEt([ModelBinder(Name = "id")] int id) => DurumuDegistir(id, randevuServisi.IptalEtAsync, "Randevu iptal edildi.");

    // Muayene notu: yalnızca ilgili veteriner (servis de ayrıca denetler).
    [ActionName("Note")]
    [Authorize(Roles = Roller.Veteriner)]
    public async Task<IActionResult> NotMetni([ModelBinder(Name = "id")] int id)
    {
        var model = await randevuServisi.NotFormunuGetirAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [ActionName("SaveNote")]
    [HttpPost, Authorize(Roles = Roller.Veteriner)]
    public async Task<IActionResult> NotKaydet(MuayeneNotuFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await randevuServisi.NotKaydetAsync(model);
            if (hata is null)
            {
                TempData["Success"] = "Muayene notu kaydedildi.";
                return RedirectToAction("Details", new { id = model.RandevuId });
            }
            ModelState.AddModelError(string.Empty, hata);
        }
        return View("Note", model);
    }

    [ActionName("Delete")]
    [HttpPost, Authorize(Roles = Roller.Yonetici)]
    public Task<IActionResult> Sil([ModelBinder(Name = "id")] int id) => DurumuDegistir(id, randevuServisi.SilAsync, "Randevu silindi.", liste: true);

    // Formdaki veteriner ve saat listeleri artık REST API'den gelir (ApiAppointmentsController).

    private async Task<IActionResult> FormuGoster(RandevuFormModeli model)
    {
        ViewBag.Options = await randevuServisi.SecenekleriGetirAsync(model);
        return View("Form", model);
    }

    private async Task<IActionResult> DurumuDegistir(int id, Func<int, Task<string?>> islem, string basarili, bool liste = false)
    {
        var hata = await islem(id);
        TempData[hata is null ? "Success" : "Error"] = hata ?? basarili;
        return liste || hata == RandevuServisi.BulunamadiMesaji
            ? RedirectToAction("Index")
            : RedirectToAction("Details", new { id });
    }
}
