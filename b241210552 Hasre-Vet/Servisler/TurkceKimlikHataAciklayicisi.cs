using Microsoft.AspNetCore.Identity;

namespace HasreVet.Servisler;

public class TurkceKimlikHataAciklayicisi : IdentityErrorDescriber
{
    private static IdentityError HataOlustur(string kod, string aciklama) => new() { Code = kod, Description = aciklama };

    public override IdentityError DefaultError() => HataOlustur(nameof(DefaultError), "Beklenmeyen bir hata oluştu.");
    public override IdentityError ConcurrencyFailure() => HataOlustur(nameof(ConcurrencyFailure), "Kayıt başka bir işlem tarafından değiştirildi. Lütfen tekrar deneyin.");
    public override IdentityError DuplicateEmail(string email) => HataOlustur(nameof(DuplicateEmail), "Bu e-posta adresi zaten kayıtlı.");
    public override IdentityError DuplicateUserName(string userName) => HataOlustur(nameof(DuplicateUserName), "Bu e-posta adresi zaten kayıtlı.");
    public override IdentityError InvalidEmail(string? email) => HataOlustur(nameof(InvalidEmail), "Geçerli bir e-posta adresi giriniz.");
    public override IdentityError InvalidUserName(string? userName) => HataOlustur(nameof(InvalidUserName), "E-posta adresi geçersiz karakter içeriyor.");
    public override IdentityError PasswordMismatch() => HataOlustur(nameof(PasswordMismatch), "Mevcut şifre hatalı.");
    public override IdentityError PasswordTooShort(int length) => HataOlustur(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalıdır.");
    public override IdentityError PasswordRequiresDigit() => HataOlustur(nameof(PasswordRequiresDigit), "Şifre en az bir rakam içermelidir.");
    public override IdentityError PasswordRequiresLower() => HataOlustur(nameof(PasswordRequiresLower), "Şifre en az bir küçük harf içermelidir.");
    public override IdentityError PasswordRequiresUpper() => HataOlustur(nameof(PasswordRequiresUpper), "Şifre en az bir büyük harf içermelidir.");
    public override IdentityError PasswordRequiresNonAlphanumeric() => HataOlustur(nameof(PasswordRequiresNonAlphanumeric), "Şifre en az bir özel karakter içermelidir.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => HataOlustur(nameof(PasswordRequiresUniqueChars), $"Şifre en az {uniqueChars} farklı karakter içermelidir.");
}
