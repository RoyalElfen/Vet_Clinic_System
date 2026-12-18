using System.Text.Json.Serialization;
namespace HasreVet.GorunumModelleri;

// REST API yanıt modelleri: veritabanı varlıkları doğrudan dışarı verilmez.
public record VeterinerSecenekYaniti([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("name")] string Ad);

public record MusaitSaatlerYaniti([property: JsonPropertyName("date")] DateOnly Tarih, [property: JsonPropertyName("serviceId")] int HizmetId, [property: JsonPropertyName("veterinarianId")] int VeterinerId, [property: JsonPropertyName("times")] List<string> Saatler);

public record AsiKaydiYaniti([property: JsonPropertyName("id")] int Id, [property: JsonPropertyName("petId")] int EvcilHayvanId, [property: JsonPropertyName("vaccineName")] string AsiAdi, [property: JsonPropertyName("appliedDate")] DateOnly UygulamaTarihi, [property: JsonPropertyName("nextDoseDate")] DateOnly? SonrakiDozTarihi);

public record HizmetIstatistikYaniti([property: JsonPropertyName("from")] DateOnly? Baslangic, [property: JsonPropertyName("to")] DateOnly? Bitis, [property: JsonPropertyName("totalAppointments")] int ToplamRandevu, [property: JsonPropertyName("totalCompletedRevenue")] decimal ToplamTamamlananGelir,
[property: JsonPropertyName("services")]     List<HizmetIstatistigi> Hizmetler);
