using HasreVet.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[Authorize(Roles = Roles.Veterinarian)]
public class VeterinarianController : Controller
{
    public IActionResult Index() => View();
}
