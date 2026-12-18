using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("AdminVeterinarians")]
public class YoneticiVeterinerlerController(VeterinerYonetimServisi veterinerYonetimServisi) : YoneticiTemelController
{
    [ActionName("Index")]
    public async Task<IActionResult> Listele([ModelBinder(Name = "q")] string? arama, [ModelBinder(Name = "page")] int sayfa = 1) => View(await veterinerYonetimServisi.SayfaGetirAsync(arama, sayfa));

    [ActionName("Create")]
    public async Task<IActionResult> Ekle()
    {
        var model = new VeterinerFormModeli();
        await veterinerYonetimServisi.SecenekleriDoldurAsync(model);
        return View("Form", model);
    }

    [ActionName("Edit")]
    public async Task<IActionResult> Duzenle([ModelBinder(Name = "id")] int id)
    {
        var model = await veterinerYonetimServisi.FormGetirAsync(id);
        return model is null ? NotFound() : View("Form", model);
    }

    [ActionName("Save")]
    [HttpPost]
    public async Task<IActionResult> Kaydet(VeterinerFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await veterinerYonetimServisi.KaydetAsync(model);
            if (hata is null)
            {
                return SonucuBildir(null, "Veteriner kaydedildi.");
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        await veterinerYonetimServisi.SecenekleriDoldurAsync(model);
        return View("Form", model);
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "id")] int id) => SonucuBildir(await veterinerYonetimServisi.SilAsync(id), "Veteriner silindi.");

    [ActionName("Availability")]
    public async Task<IActionResult> Musaitlik([ModelBinder(Name = "id")] int id, [ModelBinder(Name = "editId")] int? duzenlenenId)
    {
        var sayfa = await veterinerYonetimServisi.MusaitlikSayfasiniGetirAsync(id, duzenlenenId);
        return sayfa is null ? NotFound() : View(sayfa);
    }

    [ActionName("SaveAvailability")]
    [HttpPost]
    public async Task<IActionResult> MusaitlikKaydet([Bind(Prefix = "Form")] MusaitlikFormModeli model)
    {
        if (ModelState.IsValid)
        {
            var hata = await veterinerYonetimServisi.MusaitlikKaydetAsync(model);
            if (hata is null)
            {
                return SonucuBildir(null, "Müsaitlik kaydedildi.", "Availability", new { id = model.VeterinerId });
            }

            ModelState.AddModelError(string.Empty, hata);
        }

        var sayfa = await veterinerYonetimServisi.MusaitlikSayfasiniGetirAsync(model.VeterinerId, null);
        if (sayfa is null)
        {
            return NotFound();
        }

        sayfa.Form = model;
        return View("Availability", sayfa);
    }

    [ActionName("DeleteAvailability")]
    [HttpPost]
    public async Task<IActionResult> MusaitlikSil([ModelBinder(Name = "veterinarianId")] int veterinerId, [ModelBinder(Name = "id")] int id) =>
        SonucuBildir(await veterinerYonetimServisi.MusaitlikSilAsync(veterinerId, id), "Müsaitlik silindi.",
            "Availability", new { id = veterinerId });
}
