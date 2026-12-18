using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

public class UzmanlikServisi(ApplicationDbContext veriBaglami, YetkiBilgisi yetki)
{
    public async Task<SayfalamaListesi<UzmanlikListeOgesi>> SayfaGetirAsync(string? arama, int sayfa)
    {
        var ogeler = await veriBaglami.Uzmanliklar
            .Select(uzmanlik => new UzmanlikListeOgesi(uzmanlik.Id, uzmanlik.Ad, uzmanlik.Veterinerler.Count))
            .ToListAsync();
        return SayfalamaListesi<UzmanlikListeOgesi>.Olustur(ogeler.OrderBy(uzmanlikListeOgesi => uzmanlikListeOgesi.Ad), arama, sayfa, uzmanlikListeOgesi => uzmanlikListeOgesi.Ad);
    }

    public async Task<UzmanlikFormModeli?> FormGetirAsync(int id)
    {
        var uzmanlik = await veriBaglami.Uzmanliklar.FindAsync(id);
        return uzmanlik is null ? null : new UzmanlikFormModeli { Id = uzmanlik.Id, Ad = uzmanlik.Ad };
    }

    public async Task<string?> KaydetAsync(UzmanlikFormModeli model)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        if (string.IsNullOrWhiteSpace(model.Ad) || model.Ad.Trim().Length > 100)
        {
            return "Uzmanlık adı zorunludur ve en fazla 100 karakter olabilir.";
        }

        var tumu = await veriBaglami.Uzmanliklar.ToListAsync();
        if (tumu.Any(uzmanlik => uzmanlik.Id != model.Id && SayfalamaListesi<Uzmanlik>.AyniAdMi(uzmanlik.Ad, model.Ad)))
        {
            return "Bu adla kayıtlı bir uzmanlık zaten var.";
        }

        var uzmanlik = model.Id == 0 ? new Uzmanlik() : tumu.FirstOrDefault(uzmanlik => uzmanlik.Id == model.Id);
        if (uzmanlik is null)
        {
            return "Uzmanlık bulunamadı.";
        }

        uzmanlik.Ad = model.Ad.Trim();
        if (model.Id == 0)
        {
            veriBaglami.Uzmanliklar.Add(uzmanlik);
        }

        await veriBaglami.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SilAsync(int id)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        var uzmanlik = await veriBaglami.Uzmanliklar.Include(uzmanlik => uzmanlik.Veterinerler).FirstOrDefaultAsync(uzmanlik => uzmanlik.Id == id);
        if (uzmanlik is null)
        {
            return "Uzmanlık bulunamadı.";
        }

        if (uzmanlik.Veterinerler.Count > 0)
        {
            return $"Bu uzmanlık {uzmanlik.Veterinerler.Count} veterinere atanmış olduğu için silinemez. Önce veteriner kayıtlarından kaldırın.";
        }

        veriBaglami.Uzmanliklar.Remove(uzmanlik);
        await veriBaglami.SaveChangesAsync();
        return null;
    }
}
