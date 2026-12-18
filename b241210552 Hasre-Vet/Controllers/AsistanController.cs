using HasreVet.Modeller;
using HasreVet.Servisler.Asistan;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

// Hasre AI uçları. Kullanıcı yalnızca oturumdan alınır; POST isteklerinde antiforgery zorunludur.
[ApiController]
[Route("api/assistant")]
[Authorize(Roles = Roller.Uye)]
public class AsistanController(AsistanServisi asistan, UserManager<ApplicationUser> kullanicilar) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AsistanDurumu>> Getir() =>
        await kullanicilar.GetUserAsync(User) is { } kullanici ? asistan.DurumuGetir(kullanici) : Unauthorized();

    [HttpPost("chat")]
    public async Task<ActionResult<AsistanYaniti>> Sohbet(AsistanMesajIstegi istek, CancellationToken iptalBelirteci) =>
        await kullanicilar.GetUserAsync(User) is { } kullanici
            ? Sonuc(await asistan.SohbetAsync(kullanici, istek.Mesaj, istek.Islem, iptalBelirteci))
            : Unauthorized();

    [HttpPost("confirm")]
    public async Task<ActionResult<AsistanYaniti>> Onayla(AsistanOneriIstegi istek, CancellationToken iptalBelirteci) =>
        await kullanicilar.GetUserAsync(User) is { } kullanici
            ? Sonuc(await asistan.OnaylaAsync(kullanici, istek.OneriId, iptalBelirteci))
            : Unauthorized();

    [HttpPost("cancel")]
    public async Task<ActionResult<AsistanYaniti>> IptalEt() =>
        await kullanicilar.GetUserAsync(User) is { } kullanici ? asistan.IptalEt(kullanici) : Unauthorized();

    [HttpPost("clear")]
    public async Task<IActionResult> Temizle()
    {
        if (await kullanicilar.GetUserAsync(User) is not { } kullanici) return Unauthorized();
        asistan.Temizle(kullanici);
        return NoContent();
    }

    private ActionResult<AsistanYaniti> Sonuc(AsistanYaniti yanit) => yanit.Mesgul ? Conflict(yanit) : yanit;
}
