using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace HasreVet.GorunumModelleri;

public sealed class GecmisOlmayanTarihAttribute : ValidationAttribute, IClientModelValidator
{
    public GecmisOlmayanTarihAttribute() => ErrorMessage = "Geçmiş bir zamana randevu alınamaz.";

    public override bool IsValid(object? value) => value is null ||
        value is DateOnly tarih && tarih >= DateOnly.FromDateTime(DateTime.Today) && tarih < DateOnly.MaxValue;

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-notpastdate", ErrorMessage!);
        context.Attributes.TryAdd("data-val-notpastdate-today", DateTime.Today.ToString("yyyy-MM-dd"));
    }
}

public sealed class GelecekOlmayanTarihAttribute : ValidationAttribute, IClientModelValidator
{
    public GelecekOlmayanTarihAttribute() => ErrorMessage = "Geçerli, ileri olmayan bir tarih giriniz.";

    public override bool IsValid(object? value) => value is null ||
        value is DateOnly tarih && tarih != default && tarih <= DateOnly.FromDateTime(DateTime.Today);

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-notfuturedate", ErrorMessage!);
        context.Attributes.TryAdd("data-val-notfuturedate-today", DateTime.Today.ToString("yyyy-MM-dd"));
    }
}

public sealed class TarihSonrasiAttribute(string digerOzellik) : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var diger = context.ObjectType.GetProperty(digerOzellik)?.GetValue(context.ObjectInstance);
        return value is null || diger is null || value is DateOnly tarih && diger is DateOnly baslangic && tarih > baslangic
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage, context.MemberName is null ? null : [context.MemberName]);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-dateafter", ErrorMessage ?? "Sonraki doz tarihi uygulama tarihinden sonra olmalıdır.");
        context.Attributes.TryAdd("data-val-dateafter-other", digerOzellik);
    }
}
