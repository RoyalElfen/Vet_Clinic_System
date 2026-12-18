using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

// Üye yalnızca kendi hayvanlarını yönetir. Sahip her zaman oturumdan alınır, formdan alınmaz.
public class EvcilHayvanServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public const string UyeGerekliMesaji = "Bu işlem için üye girişi gereklidir.";
    public const string BulunamadiMesaji = "Evcil hayvan bulunamadı.";

    public async Task<List<EvcilHayvan>> HayvanlarimiGetirAsync()
    {
        if (!yetki.UyeMi || yetki.KullaniciId is not { } kullaniciId)
        {
            return [];
        }

        return await veriBaglami.EvcilHayvanlar.AsNoTracking()
            .Where(evcilHayvan => evcilHayvan.SahipId == kullaniciId).OrderBy(evcilHayvan => evcilHayvan.Ad).ToListAsync();
    }

    // Başkasının hayvanı için null döner.
    public async Task<EvcilHayvan?> HayvanimiGetirAsync(int id)
    {
        if (!yetki.UyeMi || yetki.KullaniciId is not { } kullaniciId)
        {
            return null;
        }

        return await veriBaglami.EvcilHayvanlar.AsNoTracking().FirstOrDefaultAsync(evcilHayvan => evcilHayvan.Id == id && evcilHayvan.SahipId == kullaniciId);
    }

    public async Task<EvcilHayvanFormModeli?> FormGetirAsync(int id)
    {
        var evcilHayvan = await HayvanimiGetirAsync(id);
        return evcilHayvan is null ? null : new EvcilHayvanFormModeli
        {
            Id = evcilHayvan.Id,
            Ad = evcilHayvan.Ad,
            Tur = evcilHayvan.Tur,
            Irk = evcilHayvan.Irk,
            DogumTarihi = evcilHayvan.DogumTarihi,
            Agirlik = evcilHayvan.Agirlik
        };
    }

    public async Task<string?> KaydetAsync(EvcilHayvanFormModeli model)
    {
        if (!yetki.UyeMi || yetki.KullaniciId is not { } kullaniciId)
        {
            return UyeGerekliMesaji;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        var evcilHayvan = model.Id == 0
            ? new EvcilHayvan { SahipId = kullaniciId }
            : await veriBaglami.EvcilHayvanlar.FirstOrDefaultAsync(evcilHayvan => evcilHayvan.Id == model.Id && evcilHayvan.SahipId == kullaniciId);
        if (evcilHayvan is null)
        {
            return BulunamadiMesaji;
        }

        evcilHayvan.Ad = model.Ad.Trim();
        evcilHayvan.Tur = model.Tur.Trim();
        evcilHayvan.Irk = string.IsNullOrWhiteSpace(model.Irk) ? null : model.Irk.Trim();
        evcilHayvan.DogumTarihi = model.DogumTarihi;
        evcilHayvan.Agirlik = model.Agirlik;

        if (model.Id == 0)
        {
            veriBaglami.EvcilHayvanlar.Add(evcilHayvan);
        }

        await veriBaglami.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SilAsync(int id)
    {
        if (!yetki.UyeMi || yetki.KullaniciId is not { } kullaniciId)
        {
            return UyeGerekliMesaji;
        }

        await using var islem = await veriBaglami.Database.BeginTransactionAsync();
        var evcilHayvan = await veriBaglami.EvcilHayvanlar.FirstOrDefaultAsync(evcilHayvan => evcilHayvan.Id == id && evcilHayvan.SahipId == kullaniciId);
        if (evcilHayvan is null)
        {
            return BulunamadiMesaji;
        }

        if (await veriBaglami.Randevular.AnyAsync(randevu => randevu.EvcilHayvanId == id))
        {
            return "Bu hayvana ait randevu geçmişi bulunduğu için silinemez.";
        }

        // Üye, hayvanı silerek hekimin oluşturduğu sağlık kayıtlarını silemez.
        if (await veriBaglami.AsiKayitlari.AnyAsync(asiKaydi => asiKaydi.EvcilHayvanId == id))
        {
            return "Bu hayvana ait aşı kayıtları bulunduğu için silinemez.";
        }

        veriBaglami.EvcilHayvanlar.Remove(evcilHayvan);
        await veriBaglami.SaveChangesAsync();
        await islem.CommitAsync();
        return null;
    }
}
