using Microsoft.Extensions.Configuration;
namespace HasreVet.Servisler.Asistan;

// appsettings.json "Assistant" bölümünden okunur.
public class AsistanAyarlari
{
    [ConfigurationKeyName("OllamaUrl")]
    public string OllamaAdresi { get; set; } = "http://localhost:11434/api/chat";
    [ConfigurationKeyName("Model")]
    public string Model { get; set; } = "qwen3:4b-instruct";
    [ConfigurationKeyName("Temperature")]
    public double Sicaklik { get; set; } = 0.2;
    [ConfigurationKeyName("ContextLength")]
    public int BaglamUzunlugu { get; set; } = 8192;
    [ConfigurationKeyName("TimeoutSeconds")]
    public int ZamanAsimiSaniye { get; set; } = 120;

    // Boşsa uygulamanın dinlediği adres kullanılır (/mcp).
    [ConfigurationKeyName("McpUrl")]
    public string? McpAdresi { get; set; }
}
