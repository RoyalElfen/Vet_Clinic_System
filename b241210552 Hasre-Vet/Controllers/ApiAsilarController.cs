using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Aşı geçmişi (salt okunur). Üye yalnız kendi hayvanını, veteriner yalnız hastalarını görür.
[ApiController]
[Route("api/pets/{petId:int}/vaccinations")]
[Authorize(Roles = Roller.Yonetici + "," + Roller.Veteriner + "," + Roller.Uye)]
public class ApiAsilarController(AsiServisi asiKayitlari) : ControllerBase
{
    // GET api/pets/5/vaccinations?name=kuduz&from=2026-01-01&to=2026-12-31&upcomingOnly=true
    [HttpGet]
    public async Task<ActionResult<List<AsiKaydiYaniti>>> Getir([FromRoute(Name = "petId")] int evcilHayvanId, [FromQuery(Name = "name")] string? ad, [FromQuery(Name = "from")] DateOnly? baslangic, [FromQuery(Name = "to")] DateOnly? bitis,
        [FromQuery(Name = "upcomingOnly")] bool yalnizcaYaklasanlar = false)
    {
        if (AsiServisi.AramayiDogrula(evcilHayvanId, ad, baslangic, bitis) is { } hata)
            return Problem(hata, statusCode: 400);

        // Yetkisiz ve olmayan hayvan aynı yanıtı verir; başkasının hayvanı hakkında bilgi sızmaz.
        var liste = await asiKayitlari.AraAsync(evcilHayvanId, ad, baslangic, bitis, yalnizcaYaklasanlar);
        if (liste is null) return Problem("Evcil hayvan bulunamadı.", statusCode: 404);
        return liste.Select(asiKaydi => new AsiKaydiYaniti(asiKaydi.Id, asiKaydi.EvcilHayvanId, asiKaydi.AsiAdi, asiKaydi.UygulamaTarihi, asiKaydi.SonrakiDozTarihi)).ToList();
    }
}
