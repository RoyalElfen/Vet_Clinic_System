using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Randevu formunun kullandığı REST uçları. Yetki ve sahiplik kuralları serviste uygulanır.
[ApiController]
[Route("api/appointments")]
[Authorize(Roles = Roller.Yonetici + "," + Roller.Uye)]
public class ApiRandevularController(RandevuServisi randevuServisi) : ControllerBase
{
    // GET api/appointments/veterinarians?serviceId=1
    [HttpGet("veterinarians")]
    public async Task<ActionResult<List<VeterinerSecenekYaniti>>> Veterinerler([FromQuery(Name = "serviceId")] int hizmetId)
    {
        var (durum, mesaj) = await randevuServisi.VeterinerIsteginiKontrolEtAsync(hizmetId);
        if (durum != 200) return Problem(mesaj, statusCode: durum);
        var veterinerler = await randevuServisi.VeterinerleriGetirAsync(hizmetId);
        return veterinerler.Select(secenekOgesi => new VeterinerSecenekYaniti(secenekOgesi.Id, secenekOgesi.Ad)).ToList();
    }

    // GET api/appointments/times?serviceId=1&veterinarianId=2&petId=3&date=2026-12-20&excludeId=0
    [HttpGet("times")]
    public async Task<ActionResult<MusaitSaatlerYaniti>> Saatler([FromQuery(Name = "serviceId")] int hizmetId, [FromQuery(Name = "veterinarianId")] int veterinerId, [FromQuery(Name = "petId")] int evcilHayvanId, [FromQuery(Name = "date")] DateOnly? tarih, [FromQuery(Name = "excludeId")] int haricTutulanId = 0)
    {
        if (RandevuServisi.SaatTarihiniDogrula(tarih) is { } hata) return Problem(hata, statusCode: 400);
        var gun = tarih!.Value;

        var (durum, mesaj) = await randevuServisi.SaatIsteginiKontrolEtAsync(hizmetId, veterinerId, evcilHayvanId, haricTutulanId);
        if (durum != 200) return Problem(mesaj, statusCode: durum);

        var saatler = await randevuServisi.MusaitSaatleriGetirAsync(hizmetId, veterinerId, evcilHayvanId, gun, haricTutulanId);
        return new MusaitSaatlerYaniti(gun, hizmetId, veterinerId, saatler);
    }
}
