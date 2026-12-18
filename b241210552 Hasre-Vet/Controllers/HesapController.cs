using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace HasreVet.Controllers;

[AdresAdi("Account")]
[Authorize]
public class HesapController(
    UserManager<ApplicationUser> kullaniciYoneticisi,
    SignInManager<ApplicationUser> oturumYoneticisi,
    HesapServisi hesapServisi) : Controller
{
    [ActionName("Login")]
    [AllowAnonymous]
    public async Task<IActionResult> GirisYap([ModelBinder(Name = "returnUrl")] string? donusAdresi = null)
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is not null)
        {
            return await PanelineYonlendirAsync(kullanici);
        }

        ViewData["ReturnUrl"] = donusAdresi;
        return View(new GirisFormModeli());
    }

    [ActionName("Login")]
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> GirisYap(GirisFormModeli model, [ModelBinder(Name = "returnUrl")] string? donusAdresi = null)
    {
        ViewData["ReturnUrl"] = donusAdresi;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var sonuc = await oturumYoneticisi.PasswordSignInAsync(model.Eposta, model.Sifre, model.BeniHatirla, lockoutOnFailure: true);
        if (!sonuc.Succeeded)
        {
            ModelState.AddModelError(string.Empty, sonuc.IsLockedOut
                ? "Çok fazla hatalı deneme yapıldı. Lütfen birkaç dakika sonra tekrar deneyin."
                : "E-posta veya şifre hatalı.");
            return View(model);
        }

        if (Url.IsLocalUrl(donusAdresi))
        {
            return LocalRedirect(donusAdresi);
        }

        var kullanici = await kullaniciYoneticisi.FindByNameAsync(model.Eposta);
        return await PanelineYonlendirAsync(kullanici!);
    }

    [ActionName("Register")]
    [AllowAnonymous]
    public async Task<IActionResult> KayitOl()
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        return kullanici is null ? View(new KayitFormModeli()) : await PanelineYonlendirAsync(kullanici);
    }

    [ActionName("Register")]
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> KayitOl(KayitFormModeli model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var kullanici = new ApplicationUser
        {
            UserName = model.Eposta,
            Email = model.Eposta,
            Ad = model.Ad,
            Soyad = model.Soyad,
            PhoneNumber = model.TelefonNumarasi
        };

        var sonuc = await kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre);
        if (sonuc.Succeeded)
        {
            sonuc = await kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Uye);
            if (!sonuc.Succeeded)
            {
                await kullaniciYoneticisi.DeleteAsync(kullanici);
            }
        }

        if (!sonuc.Succeeded)
        {
            HatalariEkle(sonuc);
            return View(model);
        }

        await oturumYoneticisi.SignInAsync(kullanici, isPersistent: false);
        return await PanelineYonlendirAsync(kullanici);
    }

    [ActionName("Logout")]
    [HttpPost]
    public async Task<IActionResult> CikisYap()
    {
        await oturumYoneticisi.SignOutAsync();
        return RedirectToAction("Login");
    }

    [ActionName("Profile")]
    public async Task<IActionResult> Profil()
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null)
        {
            return Challenge();
        }

        await HesapBilgisiniYukleAsync(kullanici);
        return View(new ProfilFormModeli
        {
            Ad = kullanici.Ad,
            Soyad = kullanici.Soyad,
            TelefonNumarasi = kullanici.PhoneNumber ?? string.Empty
        });
    }

    [ActionName("Profile")]
    [HttpPost]
    public async Task<IActionResult> Profil(ProfilFormModeli model)
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null)
        {
            return Challenge();
        }

        if (ModelState.IsValid)
        {
            kullanici.Ad = model.Ad;
            kullanici.Soyad = model.Soyad;
            kullanici.PhoneNumber = model.TelefonNumarasi;

            var sonuc = await kullaniciYoneticisi.UpdateAsync(kullanici);
            if (sonuc.Succeeded)
            {
                TempData["Success"] = "Profiliniz güncellendi.";
                return RedirectToAction("Profile");
            }

            HatalariEkle(sonuc);
        }

        await HesapBilgisiniYukleAsync(kullanici);
        return View(model);
    }

    [ActionName("ChangePassword")]
    public IActionResult SifreDegistir() => View(new SifreDegistirmeFormModeli());

    [ActionName("ChangePassword")]
    [HttpPost]
    public async Task<IActionResult> SifreDegistir(SifreDegistirmeFormModeli model)
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var sonuc = await kullaniciYoneticisi.ChangePasswordAsync(kullanici, model.MevcutSifre, model.YeniSifre);
        if (!sonuc.Succeeded)
        {
            HatalariEkle(sonuc);
            return View(model);
        }

        await oturumYoneticisi.RefreshSignInAsync(kullanici);
        TempData["Success"] = "Şifreniz değiştirildi.";
        return RedirectToAction("Profile");
    }

    [ActionName("Delete")]
    [HttpPost]
    public async Task<IActionResult> Sil([ModelBinder(Name = "password")] string? sifre)
    {
        var kullanici = await kullaniciYoneticisi.GetUserAsync(User);
        if (kullanici is null)
        {
            return Challenge();
        }

        var hata = await hesapServisi.SilmeEngelNedeniniGetirAsync(kullanici);
        if (hata is null && !await kullaniciYoneticisi.CheckPasswordAsync(kullanici, sifre ?? string.Empty))
        {
            hata = "Hesabınızı silmek için şifrenizi doğru girmelisiniz.";
        }

        if (hata is null && !(await kullaniciYoneticisi.DeleteAsync(kullanici)).Succeeded)
        {
            hata = "Hesap silinemedi. Lütfen tekrar deneyin.";
        }

        if (hata is not null)
        {
            TempData["Error"] = hata;
            return RedirectToAction("Profile");
        }

        await oturumYoneticisi.SignOutAsync();
        return RedirectToAction("Login");
    }

    [ActionName("AccessDenied")]
    [AllowAnonymous]
    public IActionResult ErisimEngellendi()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private async Task<IActionResult> PanelineYonlendirAsync(ApplicationUser kullanici)
    {
        if (await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Yonetici))
        {
            return RedirectToAction("Index", "Admin");
        }

        if (await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Veteriner))
        {
            return RedirectToAction("Index", "Veterinarian");
        }

        if (await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Uye))
        {
            return RedirectToAction("Index", "Member");
        }

        return RedirectToAction("Index", "Home");
    }

    private async Task HesapBilgisiniYukleAsync(ApplicationUser kullanici)
    {
        ViewData["Email"] = kullanici.Email;
        ViewData["DeleteBlockReason"] = await hesapServisi.SilmeEngelNedeniniGetirAsync(kullanici);
    }

    private void HatalariEkle(IdentityResult sonuc)
    {
        foreach (var mesaj in sonuc.Errors.Select(e => e.Description).Distinct())
        {
            ModelState.AddModelError(string.Empty, mesaj);
        }
    }
}
