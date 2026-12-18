using System.Buffers.Binary;

namespace HasreVet.Servisler;

// Yüklenen fotoğraflar uzantı, boyut, dosya yapısı ve piksel ölçüleriyle kontrol edilir; dosya adı sunucuda üretilir.
public class FotografDeposu(IWebHostEnvironment ortam)
{
    private const long EnFazlaBayt = 2 * 1024 * 1024;
    private const int EnAzPiksel = 100;
    private const int EnFazlaPiksel = 4000;
    private const string Klasor = "/uploads/vets/";

    public async Task<string?> DogrulaAsync(IFormFile dosya)
    {
        if (dosya.Length == 0 || dosya.Length > EnFazlaBayt)
        {
            return "Fotoğraf boş olamaz ve en fazla 2 MB olabilir.";
        }

        var bilgi = await IncelerAsync(dosya);
        if (bilgi is null)
        {
            return "Yalnızca geçerli ve bozulmamış JPG, PNG veya WEBP fotoğrafı yükleyebilirsiniz.";
        }

        if (bilgi.Value.Width < EnAzPiksel || bilgi.Value.Height < EnAzPiksel ||
            bilgi.Value.Width > EnFazlaPiksel || bilgi.Value.Height > EnFazlaPiksel)
        {
            return $"Fotoğraf boyutu {EnAzPiksel}x{EnAzPiksel} ile {EnFazlaPiksel}x{EnFazlaPiksel} piksel arasında olmalıdır.";
        }

        return null;
    }

    // Önce ValidateAsync ile doğrulanmış dosya için çağrılır.
    public async Task<string> KaydetAsync(IFormFile dosya)
    {
        if (await DogrulaAsync(dosya) is { } hata)
        {
            throw new InvalidOperationException(hata);
        }
        var bilgi = await IncelerAsync(dosya) ?? throw new InvalidOperationException("Fotoğraf doğrulanmamış.");
        var dosyaAdi = $"{Guid.NewGuid():N}{bilgi.Extension}";
        var klasor = Path.Combine(ortam.WebRootPath, "uploads", "vets");
        Directory.CreateDirectory(klasor);

        await using var akis = File.Create(Path.Combine(klasor, dosyaAdi));
        await dosya.CopyToAsync(akis);
        return Klasor + dosyaAdi;
    }

    // Yalnızca yüklenen dosyaları siler; projeyle gelen örnek görseller korunur.
    public void Sil(string? yol)
    {
        if (yol is null || !yol.StartsWith(Klasor))
        {
            return;
        }

        var dosya = Path.Combine(ortam.WebRootPath, "uploads", "vets", Path.GetFileName(yol));
        if (File.Exists(dosya))
        {
            File.Delete(dosya);
        }
    }

    // Dosyanın tamamı (en fazla 2 MB) okunur; uzantı, imza, bitiş yapısı ve piksel ölçüsü tutarlı olmalıdır.
    private static async Task<(string Extension, int Width, int Height)?> IncelerAsync(IFormFile dosya)
    {
        if (dosya.Length == 0 || dosya.Length > EnFazlaBayt)
        {
            return null;
        }

        var veri = new byte[dosya.Length];
        await using (var akis = dosya.OpenReadStream())
        {
            var okunan = await akis.ReadAtLeastAsync(veri, veri.Length, throwOnEndOfStream: false);
            if (okunan < veri.Length)
            {
                return null;
            }
        }

        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var boyut = uzanti switch
        {
            ".jpg" or ".jpeg" => JpegOku(veri),
            ".png" => PngOku(veri),
            ".webp" => WebpOku(veri),
            _ => null
        };

        if (boyut is null)
        {
            return null;
        }

        var normallestirilmis = uzanti == ".jpeg" ? ".jpg" : uzanti;
        return (normallestirilmis, boyut.Value.Width, boyut.Value.Height);
    }

    private static (int Width, int Height)? PngOku(byte[] d)
    {
        byte[] imza = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        byte[] bitis = [0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82];

        if (d.Length < 45 || !d.AsSpan(0, 8).SequenceEqual(imza) ||
            !d.AsSpan(12, 4).SequenceEqual("IHDR"u8) || !d.AsSpan(d.Length - 12).SequenceEqual(bitis))
        {
            return null;
        }

        var genislik = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(16, 4));
        var yukseklik = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(20, 4));
        var konum = 8;
        var goruntuVerisiVarMi = false;
        var idatVerisi = new MemoryStream();
        while (konum + 12 <= d.Length)
        {
            var uzunluk = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(konum, 4));
            if (uzunluk > d.Length - konum - 12) return null;
            var adet = (int)uzunluk;
            var blok = d.AsSpan(konum + 4, adet + 4);
            uint crc = 0xFFFFFFFF;
            foreach (var deger in blok)
            {
                crc ^= deger;
                for (var bitDegeri = 0; bitDegeri < 8; bitDegeri++)
                    crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xEDB88320u : 0u);
            }
            if (~crc != BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(konum + 8 + adet, 4))) return null;
            if (konum == 8 && adet != 13) return null;
            if (d.AsSpan(konum + 4, 4).SequenceEqual("IDAT"u8) && adet > 0)
            {
                goruntuVerisiVarMi = true;
                idatVerisi.Write(d, konum + 8, adet);
            }
            konum += adet + 12;
        }
        if (!goruntuVerisiVarMi || konum != d.Length) return null;
        if (genislik > EnFazlaPiksel * 4u || yukseklik > EnFazlaPiksel * 4u) return null;
        return IdatCozulurMu(idatVerisi.ToArray(), (int)genislik, (int)yukseklik, d[24], d[25], d[28]) ? ((int)genislik, (int)yukseklik) : null;
    }

    // PNG piksel verisi zlib ile açılır; sınırsız şişmeyi önlemek için çıktı beklenen boyutla sınırlıdır.
    private static bool IdatCozulurMu(byte[] sikistirilmis, int genislik, int yukseklik, int bitDerinligi, int renkTuru, int icIceGecme)
    {
        int kanalSayisi = renkTuru switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => 0 };
        if (kanalSayisi == 0 || bitDerinligi is not (1 or 2 or 4 or 8 or 16)) return false;

        long satirBayti = ((long)genislik * kanalSayisi * bitDerinligi + 7) / 8;
        long beklenen = (long)yukseklik * (satirBayti + 1);
        long sinir = icIceGecme == 0 ? beklenen : beklenen * 2 + 1024;

        try
        {
            using var zlibVerisi = new System.IO.Compression.ZLibStream(new MemoryStream(sikistirilmis), System.IO.Compression.CompressionMode.Decompress);
            var tampon = new byte[81920];
            long toplam = 0;
            int okunan;
            while ((okunan = zlibVerisi.Read(tampon, 0, tampon.Length)) > 0)
            {
                toplam += okunan;
                if (toplam > sinir) return false;
            }
            return icIceGecme == 0 ? toplam == beklenen : toplam > 0;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static (int Width, int Height)? JpegOku(byte[] d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8 || d[^2] != 0xFF || d[^1] != 0xD9)
        {
            return null;
        }

        var konum = 2;
        (int Width, int Height)? boyutlar = null;
        while (konum + 4 <= d.Length)
        {
            if (d[konum] != 0xFF)
            {
                return null;
            }

            var isaretci = d[konum + 1];
            if (isaretci == 0xFF)
            {
                konum++;
                continue;
            }

            // C0-CF arasında C4, C8 ve CC dışındakiler çerçeve (boyut) bilgisini taşır.
            if (isaretci is >= 0xC0 and <= 0xCF && isaretci is not (0xC4 or 0xC8 or 0xCC))
            {
                if (konum + 9 > d.Length)
                {
                    return null;
                }

                var yukseklik = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(konum + 5, 2));
                var genislik = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(konum + 7, 2));
                boyutlar = (genislik, yukseklik);
            }

            if (isaretci == 0xDA)
            {
                var taramaUzunlugu = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(konum + 2, 2));
                return taramaUzunlugu >= 6 && konum + 2 + taramaUzunlugu < d.Length - 2 ? boyutlar : null;
            }

            var bolumUzunlugu = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(konum + 2, 2));
            if (bolumUzunlugu < 2 || konum + 2 + bolumUzunlugu > d.Length - 2) return null;
            konum += 2 + bolumUzunlugu;
        }

        return null;
    }

    private static (int Width, int Height)? WebpOku(byte[] d)
    {
        if (d.Length < 30 || !d.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !d.AsSpan(8, 4).SequenceEqual("WEBP"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(4, 4)) + 8 != d.Length)
        {
            return null;
        }

        var blok = d.AsSpan(12, 4);
        var blokUzunlugu = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(16, 4));
        if (blokUzunlugu > d.Length - 20 || blokUzunlugu < 10) return null;
        if (blok.SequenceEqual("VP8 "u8))
        {
            if (d[23] != 0x9D || d[24] != 0x01 || d[25] != 0x2A)
            {
                return null;
            }

            return (BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(26, 2)) & 0x3FFF,
                BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(28, 2)) & 0x3FFF);
        }

        if (blok.SequenceEqual("VP8L"u8))
        {
            if (d[20] != 0x2F)
            {
                return null;
            }

            var genislik = 1 + (d[21] | ((d[22] & 0x3F) << 8));
            var yukseklik = 1 + ((d[22] >> 6) | (d[23] << 2) | ((d[24] & 0x0F) << 10));
            return (genislik, yukseklik);
        }

        if (blok.SequenceEqual("VP8X"u8))
        {
            return (1 + (d[24] | (d[25] << 8) | (d[26] << 16)), 1 + (d[27] | (d[28] << 8) | (d[29] << 16)));
        }

        return null;
    }
}
