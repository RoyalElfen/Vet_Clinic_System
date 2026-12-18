using HasreVet.Servisler;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Admin")]
public class YoneticiController(YonetimPaneliServisi yonetimPaneli) : YoneticiTemelController
{
    [ActionName("Index")]
    public async Task<IActionResult> PaneliGoster() => await yonetimPaneli.GetirAsync() is { } model ? View(model) : Forbid();
}
