using HasreVet.Servisler.Asistan;
using System.Text.Json.Serialization;

namespace HasreVet.GorunumModelleri;

public record AsistanMesajIstegi([property: JsonPropertyName("message")] string? Mesaj, [property: JsonPropertyName("action")] string? Islem);

public record AsistanOneriIstegi([property: JsonPropertyName("proposalId")] string? OneriId);

// Onay kartı: kimlikler tarayıcıya gönderilmez, yalnızca tek kullanımlık öneri Id'si.
public record AsistanKarti([property: JsonPropertyName("proposalId")] string OneriId, [property: JsonPropertyName("pet")] string EvcilHayvan, [property: JsonPropertyName("service")] string Hizmet, [property: JsonPropertyName("veterinarian")] string Veteriner, [property: JsonPropertyName("date")] string Tarih, [property: JsonPropertyName("time")] string Saat,
[property: JsonPropertyName("durationMinutes")]     int SureDakika, [property: JsonPropertyName("price")] string Ucret);

public record AsistanYaniti([property: JsonPropertyName("text")] string Metin, [property: JsonPropertyName("proposal")] AsistanKarti? Oneri = null, [property: JsonPropertyName("busy")] bool Mesgul = false);

public record AsistanDurumu([property: JsonPropertyName("messages")] List<SohbetMesaji> Mesajlar, [property: JsonPropertyName("proposal")] AsistanKarti? Oneri);
