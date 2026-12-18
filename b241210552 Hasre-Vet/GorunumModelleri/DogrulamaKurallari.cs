namespace HasreVet.GorunumModelleri;

public static class DogrulamaKurallari
{
    public const string SifreDeseni = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{6,100}$";
    public const string SifreMesaji = "Şifre en az 6 karakter olmalı; büyük harf, küçük harf, rakam ve özel karakter içermelidir.";
    public const string TelefonDeseni = @"^\+?[0-9 ()\-]{10,20}$";
    public const string TelefonMesaji = "Geçerli bir telefon numarası giriniz.";
}
