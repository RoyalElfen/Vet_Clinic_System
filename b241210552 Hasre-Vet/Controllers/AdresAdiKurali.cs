using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace HasreVet.Controllers;

// Sınıf adları Türkçeleşti, ancak adresler (URL) eskisi gibi kalmalı.
// Bu öznitelik, controller'ın adres içindeki adını belirler (örn. RandevularController -> /Appointments).
[AttributeUsage(AttributeTargets.Class)]
public sealed class AdresAdiAttribute(string ad) : Attribute
{
    public string Ad { get; } = ad;
}

// MVC başlarken her controller'a bakar; AdresAdi varsa adres adını onunla değiştirir.
public sealed class AdresAdiKurali : IControllerModelConvention
{
    public void Apply(ControllerModel controller)
    {
        var adres = controller.Attributes.OfType<AdresAdiAttribute>().FirstOrDefault();
        if (adres is not null) controller.ControllerName = adres.Ad;
    }
}
