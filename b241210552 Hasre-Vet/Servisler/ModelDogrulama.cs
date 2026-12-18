using System.ComponentModel.DataAnnotations;

namespace HasreVet.Servisler;

// Servisler MVC dışında çağrıldığında da aynı alan kuralları uygulanır.
public static class ModelDogrulama
{
    public static string? Kontrol(object model)
    {
        var hatalar = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), hatalar, validateAllProperties: true);
        return hatalar.Count == 0 ? null : string.Join(" ", hatalar.Select(e => e.ErrorMessage).Distinct());
    }
}
