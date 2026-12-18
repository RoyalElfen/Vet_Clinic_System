using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Yalnızca Admin: hizmet bazında randevu sayısı ve tamamlanan randevu cirosu.
[ApiController]
[Route("api/admin/service-stats")]
[Authorize(Roles = Roller.Yonetici)]
public class ApiIstatistiklerController(YonetimPaneliServisi yonetimPaneli) : ControllerBase
{
    // GET api/admin/service-stats?from=2026-01-01&to=2026-12-31
    [HttpGet]
    public async Task<ActionResult<HizmetIstatistikYaniti>> Getir([FromQuery(Name = "from")] DateOnly? baslangic, [FromQuery(Name = "to")] DateOnly? bitis)
    {
        var (ogeler, hata) = await yonetimPaneli.HizmetIstatistikleriniGetirAsync(baslangic, bitis);
        if (ogeler is null)
        {
            return Problem(hata, statusCode: hata == YetkiBilgisi.YetkiMesaji ? 403 : 400);
        }
        return new HizmetIstatistikYaniti(baslangic, bitis, ogeler.Sum(hizmetIstatistigi => hizmetIstatistigi.RandevuSayisi), ogeler.Sum(hizmetIstatistigi => hizmetIstatistigi.TamamlananGelir), ogeler);
    }
}
