using System.Text.Json;
using HasreVet.Mcp;
using HasreVet.Modeller;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace HasreVet.Servisler.Asistan;

// Araç kural gereği reddettiyse (ör. çakışma) mesaj kullanıcıya gösterilir.
public class AracReddedildiIstisnasi(string mesaj) : Exception(mesaj);

// Uygulamanın kendi /mcp ucuna gerçek MCP istemcisiyle bağlanır. Oturum açan kullanıcı adına kısa ömürlü
// bir token sunucuda üretilir; bu token modele veya tarayıcıya hiç verilmez.
public class McpAracIstemcisi(IHttpClientFactory fabrika, SignInManager<ApplicationUser> oturumYoneticisi,
    IOptionsMonitor<BearerTokenOptions> tasiyici, IOptions<AsistanAyarlari> secenekler, IServiceProvider hizmetler)
{
    public const string HttpIstemciAdi = "assistant-mcp";

    public async Task<McpClient> BaglanAsync(ApplicationUser kullanici, CancellationToken iptalBelirteci)
    {
        var kimlik = await oturumYoneticisi.CreateUserPrincipalAsync(kullanici);
        var bilet = new AuthenticationTicket(kimlik,
            new AuthenticationProperties { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5) },
            IdentityConstants.BearerScheme);
        var token = tasiyici.Get(IdentityConstants.BearerScheme).BearerTokenProtector.Protect(bilet);

        var tasima = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = UcNokta(),
            TransportMode = HttpTransportMode.StreamableHttp,
            AdditionalHeaders = new Dictionary<string, string> { ["Authorization"] = "Bearer " + token }
        }, fabrika.CreateClient(HttpIstemciAdi), ownsHttpClient: false);
        return await McpClient.CreateAsync(tasima, cancellationToken: iptalBelirteci);
    }

    // İstekteki Host başlığına güvenilmez; adres yapılandırmadan veya sunucunun dinlediği adresten alınır.
    private Uri UcNokta()
    {
        if (!string.IsNullOrWhiteSpace(secenekler.Value.McpAdresi)) return new Uri(secenekler.Value.McpAdresi);
        var adresler = hizmetler.GetService<IServer>()?.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var adres = adresler.FirstOrDefault(a => a.StartsWith("https://")) ?? adresler.FirstOrDefault()
            ?? throw new InvalidOperationException("Assistant:McpUrl ayarlanmalıdır.");
        var yerel = adres.Replace("://*", "://localhost").Replace("://+", "://localhost")
            .Replace("://0.0.0.0", "://localhost").Replace("://[::]", "://localhost");
        return new Uri(yerel.TrimEnd('/') + HasreVetMcpAraclari.Yol);
    }

    private static readonly JsonSerializerOptions JsonAyarlari = new(JsonSerializerDefaults.Web);

    public static async Task<T> CagirAsync<T>(McpClient istemci, string arac, Dictionary<string, object?>? argumanlar,
        CancellationToken iptalBelirteci)
    {
        var sonuc = await istemci.CallToolAsync(arac, argumanlar, cancellationToken: iptalBelirteci);
        var metin = string.Concat(sonuc.Content.OfType<TextContentBlock>().Select(c => c.Text));
        if (sonuc.IsError == true) throw new AracReddedildiIstisnasi(metin);
        return JsonSerializer.Deserialize<T>(metin, JsonAyarlari)!;
    }
}
