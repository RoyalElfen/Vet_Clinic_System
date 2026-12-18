using System.ComponentModel;
using System.Globalization;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using System.Text.Json.Serialization;

namespace HasreVet.Mcp;

// MCP araçları REST API ve MVC ile aynı servisleri kullanır; yetki ve sahiplik servislerde denetlenir.
// Sahip bilgisi hiçbir araçta parametre değildir: kullanıcı, Bearer token'daki oturumdan gelir.
[McpServerToolType]
public class HasreVetMcpAraclari(RandevuServisi randevuServisi, AsiServisi asiKayitlari,
    EvcilHayvanServisi evcilHayvanlar, KlinikServisi klinik, YetkiBilgisi yetki)
{
    public const string Yol = "/mcp";

    // Endpoint yalnızca Bearer token kabul eder (cookie ile CSRF riski oluşmaz).
    public static AuthorizeAttribute YetkiKurali() => new()
    {
        AuthenticationSchemes = Microsoft.AspNetCore.Identity.IdentityConstants.BearerScheme,
        Roles = Roller.Yonetici + "," + Roller.Veteriner + "," + Roller.Uye
    };

    public record MusaitSaatlerSonucu([property: JsonPropertyName("date")] string Tarih, [property: JsonPropertyName("serviceId")] int HizmetId, [property: JsonPropertyName("veterinarianId")] int VeterinerId, [property: JsonPropertyName("petId")] int EvcilHayvanId, [property: JsonPropertyName("times")] List<string> Saatler);
    public record AsiOgesi([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("vaccineName")] string AsiAdi, [property: JsonPropertyName("appliedDate")] string UygulamaTarihi, [property: JsonPropertyName("nextDoseDate")] string? SonrakiDozTarihi);
    public record AsiTakvimiSonucu([property: JsonPropertyName("petId")] int EvcilHayvanId, [property: JsonPropertyName("history")] List<AsiOgesi> Gecmis, [property: JsonPropertyName("upcoming")] List<AsiOgesi> Yaklasanlar);
    public record RandevuSonucu([property: JsonPropertyName("appointmentId")] int RandevuId, [property: JsonPropertyName("petId")] int EvcilHayvanId, [property: JsonPropertyName("status")] string Durum, [property: JsonPropertyName("start")] string Baslangic);

    public record HayvanOgesi([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("name")] string Ad, [property: JsonPropertyName("species")] string Tur);
    public record HayvanListesi([property: JsonPropertyName("pets")] List<HayvanOgesi> EvcilHayvanlar);
    public record HizmetListesi([property: JsonPropertyName("services")] List<HizmetRehberOgesi> Hizmetler);
    public record VeterinerListesi([property: JsonPropertyName("veterinarians")] List<VeterinerRehberOgesi> Veterinerler);

    [McpServerTool(Name = "hayvanlarimi_listele", ReadOnly = true)]
    [Description("Oturum açan üyenin evcil hayvanlarını kimlik (petId) ve isimleriyle döndürür. Kullanıcı hayvanını adıyla söylediğinde petId'yi buradan bulun.")]
    public async Task<HayvanListesi> HayvanlarimiListele()
    {
        if (!yetki.UyeMi) throw new McpException("Bu araç yalnızca üyelerin kendi hayvanları içindir.");
        return new HayvanListesi((await evcilHayvanlar.HayvanlarimiGetirAsync()).Select(evcilHayvan => new HayvanOgesi(evcilHayvan.Id, evcilHayvan.Ad, evcilHayvan.Tur)).ToList());
    }

    [McpServerTool(Name = "hizmetleri_listele", ReadOnly = true)]
    [Description("Klinik hizmetlerini kimlik (serviceId), isim, süre (dakika) ve ücretiyle döndürür.")]
    public async Task<HizmetListesi> Hizmetler() => new(await klinik.HizmetListesiniGetirAsync());

    [McpServerTool(Name = "veterinerleri_listele", ReadOnly = true)]
    [Description("Veterinerleri kimlik (veterinarianId), isim, uzmanlık ve verdikleri hizmetlerle döndürür. Randevu için seçilen hizmeti veren veterineri kullanın.")]
    public async Task<VeterinerListesi> Veterinerler() => new(await klinik.VeterinerListesiniGetirAsync());

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Seçilen hizmet, veteriner, evcil hayvan ve gün için boş randevu saatlerini döndürür. Tarih: yyyy-MM-dd.")]
    public async Task<MusaitSaatlerSonucu> MusaitSaatler(int serviceId, int veterinarianId, int petId, string date)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            throw new McpException("Tarih yyyy-MM-dd biçiminde olmalıdır.");
        if (RandevuServisi.SaatTarihiniDogrula(gun) is { } tarihHatasi) throw new McpException(tarihHatasi);

        var (durum, mesaj) = await randevuServisi.SaatIsteginiKontrolEtAsync(serviceId, veterinarianId, petId, 0);
        if (durum != 200) throw new McpException(mesaj ?? "İstek geçersiz.");

        var saatler = await randevuServisi.MusaitSaatleriGetirAsync(serviceId, veterinarianId, petId, gun);
        return new MusaitSaatlerSonucu(date, serviceId, veterinarianId, petId, saatler);
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Yetkili olunan bir evcil hayvanın aşı geçmişini ve yaklaşan aşılarını döndürür.")]
    public async Task<AsiTakvimiSonucu> AsiTakvimi(int petId)
    {
        var takvim = await asiKayitlari.TakvimiGetirAsync(petId);
        if (takvim is null) throw new McpException("Evcil hayvan bulunamadı veya erişim yetkiniz yok.");
        return new AsiTakvimiSonucu(petId, takvim.Gecmis.Select(OgeyeDonustur).ToList(), takvim.Yaklasanlar.Select(OgeyeDonustur).ToList());
    }

    [McpServerTool(Name = "randevu_olustur", Destructive = false)]
    [Description("Oturumu açık kullanıcının evcil hayvanı için beklemede bir randevu oluşturur. Tarih: yyyy-MM-dd, saat: HH:mm.")]
    public async Task<RandevuSonucu> RandevuOlustur(int petId, int serviceId, int veterinarianId, string date, string time)
    {
        if (!DateOnly.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun))
            throw new McpException("Tarih yyyy-MM-dd biçiminde olmalıdır.");
        if (!TimeOnly.TryParseExact(time, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var saat))
            throw new McpException("Saat HH:mm biçiminde olmalıdır.");

        var model = new RandevuFormModeli
        {
            EvcilHayvanId = petId,
            KlinikHizmetiId = serviceId,
            VeterinerId = veterinarianId,
            Tarih = gun,
            Saat = saat
        };
        // Sahiplik, çakışma, çalışma saati ve doğrulama kuralları SaveAsync içindedir.
        if (await randevuServisi.KaydetAsync(model) is { } hata) throw new McpException(hata);

        return new RandevuSonucu(model.Id, petId, "Pending", gun.ToDateTime(saat).ToString("yyyy-MM-dd HH:mm"));
    }

    private static AsiOgesi OgeyeDonustur(AsiKaydi asiKaydi) =>
        new(asiKaydi.Id, asiKaydi.AsiAdi, asiKaydi.UygulamaTarihi.ToString("yyyy-MM-dd"), asiKaydi.SonrakiDozTarihi?.ToString("yyyy-MM-dd"));
}
