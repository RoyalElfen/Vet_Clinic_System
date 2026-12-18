using System.Text;
using System.Text.RegularExpressions;
using HasreVet.Mcp;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using ModelContextProtocol.Client;

namespace HasreVet.Servisler.Asistan;

// Hasre AI: model yalnızca hangi aracın çalışacağına karar verir. Kayıt bilgileri araç sonuçlarından
// sunucuda yazılır ve her mesajda model en fazla bir kez çağrılır (araç döngüsü yoktur).
public partial class AsistanServisi(OllamaIstemcisi ollamaIstemcisi, McpAracIstemcisi mcpIstemcisi, AsistanOturumlari oturumlar,
    TimeProvider zamanSaglayicisi, ILogger<AsistanServisi> kayitci)
{
    public const string MesgulMesaji = "Önceki isteğiniz hâlâ işleniyor, lütfen bekleyin.";
    public const string ServisYokMesaji = "Hasre AI şu anda yanıt veremiyor. Yapay zekâ servisinin (Ollama) çalıştığından emin olup tekrar deneyin. Aşağıdaki hızlı işlem düğmeleri yine de kullanılabilir.";
    public const string BasarisizMesaji = "Bilgilere şu anda ulaşılamıyor. Lütfen biraz sonra tekrar deneyin.";
    public const string TibbiSoruMesaji = "Teşhis koyamam ve ilaç öneremem. Dostunuzun durumu için bir veterinerimizin muayene etmesi gerekir; dilerseniz randevu oluşturmanıza yardımcı olabilirim. Acil durumlarda lütfen kliniği hemen arayın.";
    public const string KayitDisiMesaji = "Bu bilgiyi yalnızca klinik kayıtlarından verebilirim. Lütfen “hizmet ücretleri”, “Pamuk'un aşı takvimi” veya “yarın için uygun saatler” gibi sorun.";
    public const string MevcutRandevuMesaji = "Mevcut randevularınızı görmek veya iptal etmek için “Panelim” sayfasındaki “Randevularım” düğmesini kullanabilirsiniz.";
    public const string SuresiDolduMesaji = "Bu onayın süresi dolmuş veya daha önce kullanılmış. Lütfen randevuyu yeniden isteyin.";

    // HASRE AI: Kullanıcı mesajı önce kural ve niyet kontrolünden geçer (tıbbi soru, hızlı işlem, randevu isteği).
    // Hayvan, hizmet, saat gibi bilgiler yalnızca MCP araçlarından (gerçek veriden) alınır; model uydurma bilgi veremez.
    // Randevu ancak kullanıcı onay kartındaki düğmeye basınca kaydedilir.
    public async Task<AsistanYaniti> SohbetAsync(ApplicationUser kullanici, string? mesaj, string? islem, CancellationToken iptalBelirteci = default)
    {
        var oturum = oturumlar.Getir(kullanici.Id);
        if (!oturum.Kilit.Wait(0)) return new AsistanYaniti(MesgulMesaji, Mesgul: true);
        try
        {
            var metin = (mesaj ?? "").Trim();
            if (metin.Length > 500) metin = metin[..500];
            if (metin.Length == 0 && islem is null) return new AsistanYaniti("Size nasıl yardımcı olabilirim?");

            // Yeni mesaj, bekleyen onayı geçersiz kılar.
            oturum.Oneri = null;
            oturum.Ekle("user", metin.Length > 0 ? metin : islem!);
            var yanit = await YanitlaAsync(kullanici, oturum, metin, islem, iptalBelirteci);
            oturum.Ekle("assistant", yanit.Metin);
            return yanit;
        }
        finally
        {
            oturum.Kilit.Release();
        }
    }

    // Randevu yalnızca buradan yazılır: onaylanan öneri sunucuda tutulur ve bir kez kullanılabilir.
    // Onay: öneri tek kullanımlıktır ve süresi vardır. Randevu yine RandevuServisi kurallarıyla (yetki, çakışma) oluşturulur.
    public async Task<AsistanYaniti> OnaylaAsync(ApplicationUser kullanici, string? oneriId, CancellationToken iptalBelirteci = default)
    {
        var oturum = oturumlar.Getir(kullanici.Id);
        if (!oturum.Kilit.Wait(0)) return new AsistanYaniti(MesgulMesaji, Mesgul: true);
        try
        {
            var oneri = oturum.Oneri;
            if (oneri is null || oneri.Id != oneriId || oneri.GecerlilikSonu < zamanSaglayicisi.GetUtcNow())
                return new AsistanYaniti(SuresiDolduMesaji);
            oturum.Oneri = null;

            var yanit = await GuvenliCalistirAsync(async () =>
            {
                await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
                await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.RandevuSonucu>(istemci, "randevu_olustur", new()
                {
                    ["petId"] = oneri.EvcilHayvanId, ["serviceId"] = oneri.HizmetId,
                    ["veterinarianId"] = oneri.VeterinerId, ["date"] = oneri.Tarih, ["time"] = oneri.Saat
                }, iptalBelirteci);
                return new AsistanYaniti($"Randevu talebiniz oluşturuldu: {oneri.HayvanAdi}, {oneri.HizmetAdi}, {OkunurTarih(oneri.Tarih)} {oneri.Saat}. Veteriner onayladığında kesinleşir.");
            });
            oturum.Ekle("assistant", yanit.Metin);
            return yanit;
        }
        finally
        {
            oturum.Kilit.Release();
        }
    }

    public AsistanYaniti IptalEt(ApplicationUser kullanici)
    {
        var oturum = oturumlar.Getir(kullanici.Id);
        oturum.Oneri = null;
        oturum.Ekle("assistant", "Randevu talebi iptal edildi.");
        return new AsistanYaniti("Tamam, randevu oluşturmadım.");
    }

    public AsistanDurumu DurumuGetir(ApplicationUser kullanici)
    {
        var oturum = oturumlar.Getir(kullanici.Id);
        return new AsistanDurumu(oturum.Gecmis.ToList(),
            oturum.Oneri is { } randevuOnerisi && randevuOnerisi.GecerlilikSonu > zamanSaglayicisi.GetUtcNow() ? KartOlustur(randevuOnerisi) : null);
    }

    public void Temizle(ApplicationUser kullanici) => oturumlar.Getir(kullanici.Id).Temizle();

    private async Task<AsistanYaniti> YanitlaAsync(ApplicationUser kullanici, AsistanOturumu oturum, string metin, string? islem,
        CancellationToken iptalBelirteci)
    {
        if (islem is not null)
            return await GuvenliCalistirAsync(async () =>
            {
                await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
                return await HizliIslemAsync(istemci, islem, iptalBelirteci);
            });

        if (TibbiDeseni().IsMatch(metin)) return new AsistanYaniti(TibbiSoruMesaji);
        if (MevcutRandevuDeseni().IsMatch(metin)) return new AsistanYaniti(MevcutRandevuMesaji);

        var kucukHarfli = metin.ToLower(TurkceTarihler.Kultur);
        var niyet = RandevuDeseni().IsMatch(kucukHarfli) ? "randevu_olustur"
            : SaatDeseni().IsMatch(kucukHarfli) ? "uygun_saatler"
            : kucukHarfli.Contains("aşı") && !kucukHarfli.Contains("randevu") ? "asi_takvimi"
            : UcretDeseni().IsMatch(kucukHarfli) ? "hizmetleri_listele"
            : DoktorDeseni().IsMatch(kucukHarfli) ? "veterinerleri_listele"
            : kucukHarfli.Contains("hayvanlarım") ? "hayvanlarimi_listele"
            : null;

        if (niyet is "hizmetleri_listele" or "veterinerleri_listele" or "hayvanlarimi_listele" && oturum.TaslakArac is null)
            return await DogrudanOkuAsync(kullanici, niyet, metin, iptalBelirteci);

        if (niyet is "randevu_olustur" or "uygun_saatler" || oturum.TaslakArac is not null)
        {
            var taslak = await TaslagaDevamEtAsync(kullanici, oturum, niyet, metin, iptalBelirteci);
            if (taslak is not null) return taslak;
        }

        if (niyet == "asi_takvimi")
        {
            var adiGecen = await GuvenliCalistirAsync(async () =>
            {
                await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
                var evcilHayvanlar = await HayvanlariGetirAsync(istemci, iptalBelirteci);
                if (AnilanOgeyiBul(kucukHarfli, evcilHayvanlar, hayvanOgesi => hayvanOgesi.Ad) is { } evcilHayvan) return new AsistanYaniti(await AsilariGetirAsync(istemci, evcilHayvan, iptalBelirteci));
                return kucukHarfli.Contains("aşılarım") || kucukHarfli.Contains("aşı takvimim")
                    ? await HizliIslemAsync(istemci, "vaccines", iptalBelirteci)
                    : new AsistanYaniti("");
            });
            if (adiGecen.Metin.Length > 0) return adiGecen;
        }

        var (model, basarisizlik) = await ModeleSorAsync(oturum, niyet, iptalBelirteci);
        if (model is null) return basarisizlik!;

        if (model.AracCagrilari.Count == 0)
        {
            // Araç kullanmadan ücret, saat, tarih veya işlem sonucu söylenmesine izin verilmez.
            if (model.Metin.Length == 0 || UydurmaDeseni().IsMatch(model.Metin)) return new AsistanYaniti(KayitDisiMesaji);
            return new AsistanYaniti(model.Metin);
        }

        return await GuvenliCalistirAsync(async () =>
        {
            await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
            // Randevu isteği varsa önceliklidir; okuma araçlarında en fazla iki sonuç birleştirilir.
            if (model.AracCagrilari.FirstOrDefault(aracCagrisi => aracCagrisi.Ad == "randevu_olustur") is { } randevuTalebi)
                return await OneriOlusturAsync(istemci, oturum, randevuTalebi.Argumanlar, metin, iptalBelirteci);
            var parcalar = new List<string>();
            foreach (var cagri in model.AracCagrilari.DistinctBy(aracCagrisi => aracCagrisi.Ad).Take(2))
                parcalar.Add(await OkuAsync(istemci, cagri, metin, iptalBelirteci));
            return new AsistanYaniti(string.Join("\n\n", parcalar));
        });
    }

    private async Task<(ModelYaniti?, AsistanYaniti?)> ModeleSorAsync(AsistanOturumu oturum, string? yalnizcaArac, CancellationToken iptalBelirteci)
    {
        try
        {
            return (await ollamaIstemcisi.SohbetAsync(SistemTalimati(), oturum.Gecmis, iptalBelirteci, yalnizcaArac), null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !iptalBelirteci.IsCancellationRequested)
        {
            kayitci.LogWarning(exception, "Ollama isteği başarısız.");
            return (null, new AsistanYaniti(ServisYokMesaji));
        }
    }

    private Task<AsistanYaniti> DogrudanOkuAsync(ApplicationUser kullanici, string arac, string metin, CancellationToken iptalBelirteci) =>
        GuvenliCalistirAsync(async () =>
        {
            await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
            return new AsistanYaniti(await OkuAsync(istemci, new AracCagrisi(arac, []), metin, iptalBelirteci));
        });

    // Randevu/saat isteği birkaç mesaja yayılabilir. Mesaj bu isteğe bir şey eklemiyorsa null döner.
    private async Task<AsistanYaniti?> TaslagaDevamEtAsync(ApplicationUser kullanici, AsistanOturumu oturum, string? niyet,
        string metin, CancellationToken iptalBelirteci)
    {
        var bulunan = new Dictionary<string, string>();
        var kucukHarfli = metin.ToLower(TurkceTarihler.Kultur);
        var bugun = DateOnly.FromDateTime(TurkceTarihler.SimdiGetir(zamanSaglayicisi));
        if ((TurkceTarihler.YaziyaGoreTarih(metin, bugun) ?? AcikTarih(metin, bugun)) is { } tarih) bulunan["tarih"] = tarih.ToString("yyyy-MM-dd");
        if ((TurkceTarihler.MetindenSaat(metin) ?? YalinSaat(metin)) is { } saat) bulunan["saat"] = saat;

        var baslangiclar = niyet is "randevu_olustur" or "uygun_saatler";
        if (baslangiclar && oturum.TaslakArac is null) oturum.Taslak.Clear();

        return await GuvenliCalistirAsync(async () =>
        {
            await using var istemci = await mcpIstemcisi.BaglanAsync(kullanici, iptalBelirteci);
            if (AnilanOgeyiBul(kucukHarfli, await HayvanlariGetirAsync(istemci, iptalBelirteci), hayvanOgesi => hayvanOgesi.Ad) is { } evcilHayvan) bulunan["hayvan"] = evcilHayvan.Ad;
            if (AnilanHizmet(kucukHarfli, await HizmetleriGetirAsync(istemci, iptalBelirteci)) is { } hizmet) bulunan["hizmet"] = hizmet.Ad;
            if (AnilanVeteriner(kucukHarfli, await VeterinerleriGetirAsync(istemci, iptalBelirteci)) is { } veteriner) bulunan["veteriner"] = veteriner.Ad;
            // Taslak varken ilgisiz bir mesaj normal sohbet olarak ele alınır.
            if (!baslangiclar && bulunan.Count == 0) return new AsistanYaniti("");

            var arac = niyet == "randevu_olustur" ? niyet : oturum.TaslakArac ?? niyet!;
            oturum.TaslakArac = arac;
            foreach (var oge in bulunan) oturum.Taslak[oge.Key] = oge.Value;

            if (!TamamMi(oturum, arac))
            {
                var (model, basarisizlik) = await ModeleSorAsync(oturum, arac, iptalBelirteci);
                if (model is null && bulunan.Count == 0) return basarisizlik!;
                // Model yalnızca boş kalan alanları doldurabilir.
                foreach (var oge in model?.AracCagrilari.FirstOrDefault(aracCagrisi => aracCagrisi.Ad == arac)?.Argumanlar ?? [])
                    if (!string.IsNullOrWhiteSpace(oge.Value)) oturum.Taslak.TryAdd(oge.Key, oge.Value);
            }

            var argumanlar = new Dictionary<string, string>(oturum.Taslak, StringComparer.OrdinalIgnoreCase);
            if (arac == "uygun_saatler")
            {
                var cevap = await OkuAsync(istemci, new AracCagrisi(arac, argumanlar), "", iptalBelirteci);
                if (TamamMi(oturum, arac)) oturum.TaslagiTemizle();
                return new AsistanYaniti(cevap);
            }

            var yanit = await OneriOlusturAsync(istemci, oturum, argumanlar, "", iptalBelirteci);
            if (yanit.Oneri is not null) oturum.TaslagiTemizle();
            return yanit;
        }) is { Metin.Length: > 0 } sonuc ? sonuc : null;
    }

    private static bool TamamMi(AsistanOturumu oturum, string arac) =>
        oturum.Taslak.ContainsKey("hizmet") && oturum.Taslak.ContainsKey("tarih")
        && (arac == "uygun_saatler" || oturum.Taslak.ContainsKey("saat"));

    private static bool KelimeVarMi(string metin, string kelime) =>
        Regex.IsMatch(metin, @"(?<!\p{L})" + Regex.Escape(kelime) + @"(?!\p{L})");

    private static T? AnilanOgeyiBul<T>(string kucukHarfli, List<T> ogeler, Func<T, string> ad) where T : class
    {
        var eslesmeler = ogeler.Where(i => KelimeVarMi(kucukHarfli, ad(i).ToLower(TurkceTarihler.Kultur))).ToList();
        return eslesmeler.Count == 1 ? eslesmeler[0] : null;
    }

    // "muayene" gibi ayırt edici tek kelime de hizmeti belirtir.
    private static HizmetRehberOgesi? AnilanHizmet(string kucukHarfli, List<HizmetRehberOgesi> hizmetler)
    {
        var tam = hizmetler.Where(hizmetRehberOgesi => kucukHarfli.Contains(hizmetRehberOgesi.Ad.ToLower(TurkceTarihler.Kultur))).ToList();
        if (tam.Count == 1) return tam[0];
        var kismi = hizmetler.Where(hizmetRehberOgesi => hizmetRehberOgesi.Ad.ToLower(TurkceTarihler.Kultur).Split(' ')
            .Where(w => w.Length >= 3 && w is not ("genel" or "sağlığı" or "testleri"))
            .Any(w => Regex.IsMatch(kucukHarfli, @"(?<!\p{L})" + Regex.Escape(w)))).ToList();
        return kismi.Count == 1 ? kismi[0] : null;
    }

    private static VeterinerRehberOgesi? AnilanVeteriner(string kucukHarfli, List<VeterinerRehberOgesi> veterinerler)
    {
        var eslesmeler = veterinerler.Where(veterinerRehberOgesi => veterinerRehberOgesi.Ad.ToLower(TurkceTarihler.Kultur).Split(' ')
            .Any(parca => parca.Length >= 3 && KelimeVarMi(kucukHarfli, parca))).ToList();
        return eslesmeler.Count == 1 ? eslesmeler[0] : null;
    }

    private static DateOnly? AcikTarih(string metin, DateOnly bugun)
    {
        var eslesme = Regex.Match(metin, @"\b(\d{4}-\d{2}-\d{2}|\d{1,2}\.\d{1,2}\.\d{4})\b");
        return eslesme.Success ? TurkceTarihler.Cozumle(eslesme.Value, bugun) : null;
    }

    // Yalnızca "11" veya "10.30" yazılmışsa saat kabul edilir.
    private static string? YalinSaat(string metin) =>
        Regex.IsMatch(metin, @"^\s*\d{1,2}([:.]\d{2})?\s*$") ? TurkceTarihler.Normallestir(metin) : null;

    private async Task<AsistanYaniti> GuvenliCalistirAsync(Func<Task<AsistanYaniti>> calisacakIs)
    {
        try
        {
            return await calisacakIs();
        }
        catch (AracReddedildiIstisnasi exception)
        {
            // SDK araç hatalarına İngilizce bir ön ek koyar; yalnızca Türkçe açıklama gösterilir.
            var ayrinti = exception.Message;
            var sira = ayrinti.IndexOf("': ", StringComparison.Ordinal);
            return new AsistanYaniti(sira >= 0 ? ayrinti[(sira + 3)..] : ayrinti);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            kayitci.LogError(exception, "Hasre AI araç çağrısı başarısız.");
            return new AsistanYaniti(BasarisizMesaji);
        }
    }

    private async Task<AsistanYaniti> HizliIslemAsync(McpClient istemci, string islem, CancellationToken iptalBelirteci)
    {
        switch (islem)
        {
            case "pets":
                return new AsistanYaniti(HayvanlariBicimle(await HayvanlariGetirAsync(istemci, iptalBelirteci)));
            case "services":
                return new AsistanYaniti(HizmetleriBicimle(await HizmetleriGetirAsync(istemci, iptalBelirteci)));
            case "vaccines":
            {
                var evcilHayvanlar = await HayvanlariGetirAsync(istemci, iptalBelirteci);
                if (evcilHayvanlar.Count == 0) return new AsistanYaniti(HayvanlariBicimle(evcilHayvanlar));
                var parcalar = new List<string>();
                foreach (var evcilHayvan in evcilHayvanlar.Take(5)) parcalar.Add(await AsilariGetirAsync(istemci, evcilHayvan, iptalBelirteci));
                return new AsistanYaniti(string.Join("\n\n", parcalar));
            }
            case "book":
            case "slots":
            {
                var evcilHayvanlar = await HayvanlariGetirAsync(istemci, iptalBelirteci);
                if (evcilHayvanlar.Count == 0) return new AsistanYaniti("Randevu için önce “Panelim” sayfasından bir hayvan ekleyin.");
                var giris = islem == "book"
                    ? "Hangi hayvanınız, hangi hizmet, hangi gün ve saat? Örnek: “" + evcilHayvanlar[0].Ad + " için yarın saat 10:00 genel muayene randevusu al.”"
                    : "Hangi hizmet ve hangi gün için? Örnek: “Yarın genel muayene için uygun saatler neler?”";
                return new AsistanYaniti($"{giris}\n\n{HayvanlariBicimle(evcilHayvanlar)}\n\n{HizmetleriBicimle(await HizmetleriGetirAsync(istemci, iptalBelirteci))}");
            }
            default:
                return new AsistanYaniti("Bu işlemi tanımıyorum.");
        }
    }

    private async Task<string> OkuAsync(McpClient istemci, AracCagrisi cagri, string metin, CancellationToken iptalBelirteci)
    {
        switch (cagri.Ad)
        {
            case "hayvanlarimi_listele":
                return HayvanlariBicimle(await HayvanlariGetirAsync(istemci, iptalBelirteci));
            case "hizmetleri_listele":
                return HizmetleriBicimle(await HizmetleriGetirAsync(istemci, iptalBelirteci));
            case "veterinerleri_listele":
                var veterinerler = await VeterinerleriGetirAsync(istemci, iptalBelirteci);
                return veterinerler.Count == 0 ? "Kayıtlı veteriner bulunmuyor." : "Veterinerlerimiz:\n" + string.Join("\n", veterinerler.Select(veterinerRehberOgesi =>
                    $"• {veterinerRehberOgesi.Ad} — {(veterinerRehberOgesi.Uzmanliklar.Count == 0 ? "uzmanlık belirtilmemiş" : string.Join(", ", veterinerRehberOgesi.Uzmanliklar))} (hizmetler: {string.Join(", ", veterinerRehberOgesi.Hizmetler.Select(secenekOgesi => secenekOgesi.Ad))})"));
            case "asi_takvimi":
            {
                var evcilHayvanlar = await HayvanlariGetirAsync(istemci, iptalBelirteci);
                var evcilHayvan = Eslestir(evcilHayvanlar, hayvanOgesi => hayvanOgesi.Ad, cagri.Argumanlar.GetValueOrDefault("hayvan"));
                if (evcilHayvan is null && evcilHayvanlar.Count == 1 && string.IsNullOrWhiteSpace(cagri.Argumanlar.GetValueOrDefault("hayvan"))) evcilHayvan = evcilHayvanlar[0];
                return evcilHayvan is null ? "Hangi hayvanınız için? " + HayvanlariBicimle(evcilHayvanlar) : await AsilariGetirAsync(istemci, evcilHayvan, iptalBelirteci);
            }
            case "uygun_saatler":
            {
                var (istek, soru) = await TalebiCozAsync(istemci, cagri.Argumanlar, metin, saatGerekli: false, iptalBelirteci);
                if (istek is null) return soru!;
                var satirlar = new List<string>();
                foreach (var veteriner in istek.Veterinerler)
                {
                    var saatler = await SaatleriGetirAsync(istemci, istek, veteriner.Id, iptalBelirteci);
                    satirlar.Add($"• {veteriner.Ad}: {(saatler.Count == 0 ? "boş saat yok" : string.Join(", ", saatler.Take(12)) + (saatler.Count > 12 ? " …" : ""))}");
                }
                return $"{OkunurTarih(istek.Tarih)} günü {istek.Hizmet.Ad} için uygun saatler ({istek.EvcilHayvan.Ad}):\n{string.Join("\n", satirlar)}";
            }
            default:
                return KayitDisiMesaji;
        }
    }

    // Randevu yazılmaz; bilgiler doğrulanıp onay kartı hazırlanır.
    private async Task<AsistanYaniti> OneriOlusturAsync(McpClient istemci, AsistanOturumu oturum, Dictionary<string, string> argumanlar,
        string metin, CancellationToken iptalBelirteci)
    {
        var (istek, soru) = await TalebiCozAsync(istemci, argumanlar, metin, saatGerekli: true, iptalBelirteci);
        if (istek is null) return new AsistanYaniti(soru!);

        var bos = new List<string>();
        foreach (var veteriner in istek.Veterinerler)
        {
            var saatler = await SaatleriGetirAsync(istemci, istek, veteriner.Id, iptalBelirteci);
            bos.AddRange(saatler);
            if (!saatler.Contains(istek.Saat!)) continue;

            var oneri = new RandevuOnerisi(Guid.NewGuid().ToString("N"), istek.EvcilHayvan.Id, istek.Hizmet.Id, veteriner.Id,
                istek.Tarih, istek.Saat!, istek.EvcilHayvan.Ad, istek.Hizmet.Ad, veteriner.Ad,
                istek.Hizmet.SureDakika, istek.Hizmet.Ucret, zamanSaglayicisi.GetUtcNow().AddMinutes(5));
            oturum.Oneri = oneri;
            return new AsistanYaniti("Randevu bilgilerini kontrol edin. Onaylamadan kayıt oluşturulmaz.", KartOlustur(oneri));
        }

        var secenekler = bos.Distinct().Order().Take(12).ToList();
        return new AsistanYaniti(secenekler.Count == 0
            ? $"{OkunurTarih(istek.Tarih)} günü {istek.Hizmet.Ad} için boş saat yok. Başka bir gün söyleyebilir misiniz?"
            : $"{OkunurTarih(istek.Tarih)} {istek.Saat} uygun değil. Uygun saatler: {string.Join(", ", secenekler)}");
    }

    private record RandevuTalebi(HasreVetMcpAraclari.HayvanOgesi EvcilHayvan, HizmetRehberOgesi Hizmet,
        List<VeterinerRehberOgesi> Veterinerler, string Tarih, string? Saat);

    // Modelin verdiği isimleri, oturum sahibinin MCP araç sonuçlarındaki kayıtlarla eşleştirir.
    private async Task<(RandevuTalebi?, string?)> TalebiCozAsync(McpClient istemci, Dictionary<string, string> argumanlar, string metin,
        bool saatGerekli, CancellationToken iptalBelirteci)
    {
        var evcilHayvanlar = await HayvanlariGetirAsync(istemci, iptalBelirteci);
        if (evcilHayvanlar.Count == 0) return (null, "Randevu için önce “Panelim” sayfasından bir hayvan ekleyin.");
        var hayvanAdi = argumanlar.GetValueOrDefault("hayvan");
        var evcilHayvan = string.IsNullOrWhiteSpace(hayvanAdi) && evcilHayvanlar.Count == 1 ? evcilHayvanlar[0] : Eslestir(evcilHayvanlar, hayvanOgesi => hayvanOgesi.Ad, hayvanAdi);
        if (evcilHayvan is null) return (null, "Hangi hayvanınız için? " + HayvanlariBicimle(evcilHayvanlar));

        var hizmetler = await HizmetleriGetirAsync(istemci, iptalBelirteci);
        var hizmet = Eslestir(hizmetler, hizmetRehberOgesi => hizmetRehberOgesi.Ad, argumanlar.GetValueOrDefault("hizmet"));
        if (hizmet is null) return (null, "Hangi hizmet için?\n" + HizmetleriBicimle(hizmetler));

        var bugun = DateOnly.FromDateTime(TurkceTarihler.SimdiGetir(zamanSaglayicisi));
        // Kullanıcının bu mesajdaki "yarın" gibi ifadesi, modelin hesapladığı tarihten önceliklidir.
        var tarih = TurkceTarihler.YaziyaGoreTarih(metin, bugun) ?? TurkceTarihler.Cozumle(argumanlar.GetValueOrDefault("tarih"), bugun);
        if (tarih is null) return (null, "Hangi gün için? (ör. yarın, salı veya 18.12.2026)");
        if (tarih < bugun) return (null, "Geçmiş bir güne randevu alınamaz. Hangi gün için istersiniz?");

        var saat = TurkceTarihler.MetindenSaat(metin) ?? TurkceTarihler.Normallestir(argumanlar.GetValueOrDefault("saat"));
        if (saatGerekli && saat is null) return (null, $"{OkunurTarih(tarih.Value.ToString("yyyy-MM-dd"))} günü saat kaçta olsun?");

        var veterinerler = (await VeterinerleriGetirAsync(istemci, iptalBelirteci)).Where(veterinerRehberOgesi => veterinerRehberOgesi.Hizmetler.Any(secenekOgesi => secenekOgesi.Id == hizmet.Id)).ToList();
        var veterinerAdi = argumanlar.GetValueOrDefault("veteriner");
        if (!string.IsNullOrWhiteSpace(veterinerAdi) && Eslestir(veterinerler, veterinerRehberOgesi => veterinerRehberOgesi.Ad, veterinerAdi) is { } secilen) veterinerler = [secilen];
        else if (!string.IsNullOrWhiteSpace(veterinerAdi) && metin.Contains(veterinerAdi, StringComparison.OrdinalIgnoreCase))
            return (null, $"Bu hizmeti veren böyle bir veteriner bulamadım. Seçenekler: {string.Join(", ", veterinerler.Select(veterinerRehberOgesi => veterinerRehberOgesi.Ad))}");
        if (veterinerler.Count == 0) return (null, "Bu hizmeti veren veteriner bulunmuyor.");

        return (new RandevuTalebi(evcilHayvan, hizmet, veterinerler, tarih.Value.ToString("yyyy-MM-dd"), saat), null);
    }

    private static T? Eslestir<T>(List<T> ogeler, Func<T, string> ad, string? istenen) where T : class
    {
        // "Pamuk'un" gibi ekler atılır.
        var anahtar = (istenen ?? "").Split('\'', '’')[0].Trim().ToLower(TurkceTarihler.Kultur);
        if (anahtar.Length == 0) return null;
        var tamEslesme = ogeler.Where(i => ad(i).ToLower(TurkceTarihler.Kultur) == anahtar).ToList();
        if (tamEslesme.Count > 0) return tamEslesme.Count == 1 ? tamEslesme[0] : null;
        var kismi = ogeler.Where(i => ad(i).ToLower(TurkceTarihler.Kultur).Contains(anahtar)
            || anahtar.Contains(ad(i).ToLower(TurkceTarihler.Kultur))).ToList();
        return kismi.Count == 1 ? kismi[0] : null;
    }

    private static async Task<List<HasreVetMcpAraclari.HayvanOgesi>> HayvanlariGetirAsync(McpClient istemci, CancellationToken iptalBelirteci) =>
        (await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.HayvanListesi>(istemci, "hayvanlarimi_listele", null, iptalBelirteci)).EvcilHayvanlar;

    private static async Task<List<HizmetRehberOgesi>> HizmetleriGetirAsync(McpClient istemci, CancellationToken iptalBelirteci) =>
        (await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.HizmetListesi>(istemci, "hizmetleri_listele", null, iptalBelirteci)).Hizmetler;

    private static async Task<List<VeterinerRehberOgesi>> VeterinerleriGetirAsync(McpClient istemci, CancellationToken iptalBelirteci) =>
        (await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.VeterinerListesi>(istemci, "veterinerleri_listele", null, iptalBelirteci)).Veterinerler;

    private static async Task<List<string>> SaatleriGetirAsync(McpClient istemci, RandevuTalebi istek, int veterinerId, CancellationToken iptalBelirteci) =>
        (await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.MusaitSaatlerSonucu>(istemci, "uygun_saatler", new()
        {
            ["serviceId"] = istek.Hizmet.Id, ["veterinarianId"] = veterinerId, ["petId"] = istek.EvcilHayvan.Id, ["date"] = istek.Tarih
        }, iptalBelirteci)).Saatler;

    private static async Task<string> AsilariGetirAsync(McpClient istemci, HasreVetMcpAraclari.HayvanOgesi evcilHayvan, CancellationToken iptalBelirteci)
    {
        var takvim = await McpAracIstemcisi.CagirAsync<HasreVetMcpAraclari.AsiTakvimiSonucu>(istemci, "asi_takvimi",
            new() { ["petId"] = evcilHayvan.Id }, iptalBelirteci);
        if (takvim.Gecmis.Count == 0) return $"{evcilHayvan.Ad} için kayıtlı aşı bulunmuyor.";
        var sonuc = new StringBuilder($"{evcilHayvan.Ad} — aşı geçmişi:");
        foreach (var asiOgesi in takvim.Gecmis.Take(10)) sonuc.Append($"\n• {asiOgesi.AsiAdi}: {OkunurTarih(asiOgesi.UygulamaTarihi)}");
        sonuc.Append(takvim.Yaklasanlar.Count == 0 ? "\nYaklaşan doz yok." : "\nYaklaşan dozlar:");
        foreach (var asiOgesi in takvim.Yaklasanlar) sonuc.Append($"\n• {asiOgesi.AsiAdi}: {OkunurTarih(asiOgesi.SonrakiDozTarihi!)}");
        return sonuc.ToString();
    }

    private static string HayvanlariBicimle(List<HasreVetMcpAraclari.HayvanOgesi> evcilHayvanlar) => evcilHayvanlar.Count == 0
        ? "Kayıtlı hayvanınız yok. “Panelim” sayfasından ekleyebilirsiniz."
        : "Hayvanlarınız:\n" + string.Join("\n", evcilHayvanlar.Select(hayvanOgesi => $"• {hayvanOgesi.Ad} ({hayvanOgesi.Tur})"));

    private static string HizmetleriBicimle(List<HizmetRehberOgesi> hizmetler) => hizmetler.Count == 0
        ? "Kayıtlı hizmet bulunmuyor."
        : "Hizmetler ve ücretler:\n" + string.Join("\n", hizmetler.Select(hizmetRehberOgesi =>
            $"• {hizmetRehberOgesi.Ad}: {hizmetRehberOgesi.SureDakika} dk, {hizmetRehberOgesi.Ucret.ToString("N2", TurkceTarihler.Kultur)} ₺"));

    private static string OkunurTarih(string tarih) =>
        DateOnly.ParseExact(tarih, "yyyy-MM-dd").ToString("d MMMM yyyy dddd", TurkceTarihler.Kultur);

    private static AsistanKarti KartOlustur(RandevuOnerisi randevuOnerisi) => new(randevuOnerisi.Id, randevuOnerisi.HayvanAdi, randevuOnerisi.HizmetAdi, randevuOnerisi.VeterinerAdi,
        OkunurTarih(randevuOnerisi.Tarih), randevuOnerisi.Saat, randevuOnerisi.SureDakika, randevuOnerisi.Ucret.ToString("N2", TurkceTarihler.Kultur) + " ₺");

    private string SistemTalimati()
    {
        var simdi = TurkceTarihler.SimdiGetir(zamanSaglayicisi);
        return $"""
            Sen Hasre Vet kliniğinin asistanı Hasre AI'sın. Her zaman Türkçe, kısa ve anlaşılır yaz.
            Şu an (Türkiye): {simdi.ToString("yyyy-MM-dd HH:mm dddd", TurkceTarihler.Kultur)}.
            Hayvan, aşı, hizmet, ücret, veteriner, saat ve randevu bilgisi için mutlaka araç çağır; asla bilgi uydurma.
            Randevu isteğinde hayvan, hizmet, tarih ve saat belliyse randevu_olustur çağır; eksik olanı kısaca sor.
            Kullanıcının söylemediği hayvan, saat veya veteriner adını kendin ekleme.
            Teşhis koyma, ilaç veya doz önerme; veterinere yönlendir.
            Klinik dışı konulara girme.
            """;
    }

    [GeneratedRegex(@"randevularım|randevum |iptal", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MevcutRandevuDeseni();

    // Küçük harfe çevrilmiş metinde aranır.
    [GeneratedRegex(@"randevu.*(\bal\b|almak|alabilir|oluştur|ayarla|istiyorum|yap)|(\bal\b|almak|oluştur|ayarla).*randevu")]
    private static partial Regex RandevuDeseni();

    [GeneratedRegex(@"(uygun|boş|müsait).*saat|saat.*(uygun|boş|müsait)")]
    private static partial Regex SaatDeseni();

    [GeneratedRegex(@"ücret|fiyat|kaç para|kaç tl|hizmet")]
    private static partial Regex UcretDeseni();

    [GeneratedRegex(@"veteriner|hekim|uzman|doktor")]
    private static partial Regex DoktorDeseni();

    [GeneratedRegex(@"ilaç|ilac|antibiyotik|ağrı kesici|parasetamol|tedavi|teşhis|kusuyor|kusma|ishal|ateşi|kanıyor|kanama|zehir|yemiyor|öksür|ne vermeliyim|neyi var", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TibbiDeseni();

    [GeneratedRegex(@"₺|\bTL\b|\b\d{1,2}[:.]\d{2}\b|\b\d{4}-\d{2}-\d{2}\b|oluşturuldu|oluşturdum|kaydedildi|onaylandı", RegexOptions.IgnoreCase)]
    private static partial Regex UydurmaDeseni();
}
