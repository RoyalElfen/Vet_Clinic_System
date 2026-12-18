using System.Globalization;
using HasreVet.Data;
using HasreVet.Modeller;
using HasreVet.GorunumModelleri;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Servisler;

public class VeterinerYonetimServisi(ApplicationDbContext veriBaglami, UserManager<ApplicationUser> kullaniciYoneticisi, FotografDeposu fotograflar, YetkiBilgisi yetki)
{
    public async Task<SayfalamaListesi<VeterinerListeOgesi>> SayfaGetirAsync(string? arama, int sayfa)
    {
        var veterinerler = await veriBaglami.Veterinerler.AsNoTracking()
            .Include(veteriner => veteriner.Kullanici)
            .Include(veteriner => veteriner.Uzmanliklar)
            .Include(veteriner => veteriner.VeterinerHizmetleri)
            .OrderBy(veteriner => veteriner.Id)
            .ToListAsync();

        var ogeler = veterinerler.Select(veteriner => new VeterinerListeOgesi(
            veteriner.Id, $"{veteriner.Kullanici!.Ad} {veteriner.Kullanici.Soyad}", veteriner.Kullanici.Email!, veteriner.Kullanici.PhoneNumber, veteriner.FotografYolu,
            veteriner.Uzmanliklar.Select(uzmanlik => uzmanlik.Ad).Order().ToList(), veteriner.VeterinerHizmetleri.Count));

        return SayfalamaListesi<VeterinerListeOgesi>.Olustur(ogeler, arama, sayfa,
            veterinerListeOgesi => $"{veterinerListeOgesi.TamAd} {veterinerListeOgesi.Eposta} {string.Join(' ', veterinerListeOgesi.Uzmanliklar)}");
    }

    public async Task SecenekleriDoldurAsync(VeterinerFormModeli model)
    {
        model.UzmanlikSecenekleri = (await veriBaglami.Uzmanliklar.Select(uzmanlik => new SecenekOgesi(uzmanlik.Id, uzmanlik.Ad)).ToListAsync())
            .OrderBy(secenekOgesi => secenekOgesi.Ad).ToList();
        model.HizmetSecenekleri = await veriBaglami.KlinikHizmetleri.OrderBy(klinikHizmeti => klinikHizmeti.Id)
            .Select(klinikHizmeti => new SecenekOgesi(klinikHizmeti.Id, klinikHizmeti.Ad)).ToListAsync();

        if (model.Id != 0)
        {
            model.FotografYolu = await veriBaglami.Veterinerler.Where(veteriner => veteriner.Id == model.Id).Select(veteriner => veteriner.FotografYolu).FirstOrDefaultAsync();
        }
    }

    public async Task<VeterinerFormModeli?> FormGetirAsync(int id)
    {
        var veteriner = await YukleAsync(id);
        if (veteriner is null)
        {
            return null;
        }

        var model = new VeterinerFormModeli
        {
            Id = veteriner.Id,
            Ad = veteriner.Kullanici!.Ad,
            Soyad = veteriner.Kullanici.Soyad,
            Eposta = veteriner.Kullanici.Email!,
            TelefonNumarasi = veteriner.Kullanici.PhoneNumber ?? string.Empty,
            UzmanlikIdleri = veteriner.Uzmanliklar.Select(uzmanlik => uzmanlik.Id).ToList(),
            HizmetIdleri = veteriner.VeterinerHizmetleri.Select(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId).ToList()
        };
        await SecenekleriDoldurAsync(model);
        return model;
    }

    // Identity hesabı, rol ve veteriner kaydı tek transaction içinde kaydedilir.
    public async Task<string?> KaydetAsync(VeterinerFormModeli model)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        var yeniMi = model.Id == 0;
        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }
        if (yeniMi && string.IsNullOrEmpty(model.Sifre))
        {
            return "Yeni veteriner için başlangıç şifresi zorunludur.";
        }

        if (string.IsNullOrWhiteSpace(model.Ad) || string.IsNullOrWhiteSpace(model.Soyad) ||
            string.IsNullOrWhiteSpace(model.Eposta) || string.IsNullOrWhiteSpace(model.TelefonNumarasi))
        {
            return "Ad, soyad, e-posta ve telefon zorunludur.";
        }

        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(model.Eposta.Trim()))
        {
            return "Geçerli bir e-posta adresi giriniz.";
        }

        // Geçersiz uzmanlık veya hizmet kimlikleri sessizce atlanmaz, hata olarak döner.
        var uzmanlikIdleri = model.UzmanlikIdleri.Distinct().ToList();
        var hizmetIdleri = model.HizmetIdleri.Distinct().ToList();
        if (await veriBaglami.Uzmanliklar.CountAsync(uzmanlik => uzmanlikIdleri.Contains(uzmanlik.Id)) != uzmanlikIdleri.Count)
        {
            return "Seçilen uzmanlıklardan biri bulunamadı.";
        }

        if (await veriBaglami.KlinikHizmetleri.CountAsync(klinikHizmeti => hizmetIdleri.Contains(klinikHizmeti.Id)) != hizmetIdleri.Count)
        {
            return "Seçilen hizmetlerden biri bulunamadı.";
        }

        if (model.Fotograf is not null && await fotograflar.DogrulaAsync(model.Fotograf) is { } fotografHatasi)
        {
            return fotografHatasi;
        }

        var veteriner = yeniMi ? new Veteriner { Kullanici = new ApplicationUser() } : await YukleAsync(model.Id);
        if (veteriner is null)
        {
            return "Veteriner bulunamadı.";
        }

        var kullanici = veteriner.Kullanici!;
        var eposta = model.Eposta.Trim();
        var mevcut = await kullaniciYoneticisi.FindByEmailAsync(eposta);
        if (mevcut is not null && (yeniMi || mevcut.Id != kullanici.Id))
        {
            return "Bu e-posta adresi zaten kayıtlı.";
        }

        // Commit edilmeden çıkılırsa yapılan bütün değişiklikler geri alınır.
        await using var islem = await veriBaglami.Database.BeginTransactionAsync();

        kullanici.Ad = model.Ad.Trim();
        kullanici.Soyad = model.Soyad.Trim();
        kullanici.PhoneNumber = model.TelefonNumarasi.Trim();
        kullanici.Email = eposta;
        kullanici.UserName = eposta;

        var sonuc = yeniMi ? await kullaniciYoneticisi.CreateAsync(kullanici, model.Sifre!) : await kullaniciYoneticisi.UpdateAsync(kullanici);
        if (sonuc.Succeeded && !await kullaniciYoneticisi.IsInRoleAsync(kullanici, Roller.Veteriner))
        {
            sonuc = await kullaniciYoneticisi.AddToRoleAsync(kullanici, Roller.Veteriner);
        }

        if (sonuc.Succeeded && !yeniMi && !string.IsNullOrEmpty(model.Sifre))
        {
            var token = await kullaniciYoneticisi.GeneratePasswordResetTokenAsync(kullanici);
            sonuc = await kullaniciYoneticisi.ResetPasswordAsync(kullanici, token, model.Sifre);
        }

        if (!sonuc.Succeeded)
        {
            return string.Join(" ", sonuc.Errors.Select(e => e.Description).Distinct());
        }

        if (yeniMi)
        {
            veteriner.KullaniciId = kullanici.Id;
            veriBaglami.Veterinerler.Add(veteriner);
        }

        await SecimleriAyarlaAsync(veteriner, model);

        var eskiFotograf = veteriner.FotografYolu;
        string? yeniFotograf = null;
        if (model.Fotograf is not null)
        {
            veteriner.FotografYolu = yeniFotograf = await fotograflar.KaydetAsync(model.Fotograf);
        }
        else if (model.FotografiKaldir)
        {
            veteriner.FotografYolu = null;
        }

        try
        {
            await veriBaglami.SaveChangesAsync();
            await islem.CommitAsync();
        }
        catch
        {
            fotograflar.Sil(yeniFotograf);
            throw;
        }

        if (eskiFotograf != veteriner.FotografYolu)
        {
            fotograflar.Sil(eskiFotograf);
        }

        return null;
    }

    public async Task<string?> SilAsync(int id)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        var veteriner = await YukleAsync(id);
        if (veteriner is null)
        {
            return "Veteriner bulunamadı.";
        }

        if (await veriBaglami.Randevular.AnyAsync(randevu => randevu.VeterinerId == id))
        {
            return "Bu veterinere ait randevu geçmişi bulunduğu için kayıt silinemez.";
        }

        if (await veriBaglami.EvcilHayvanlar.AnyAsync(evcilHayvan => evcilHayvan.SahipId == veteriner.KullaniciId))
        {
            return "Bu kullanıcıya kayıtlı evcil hayvanlar bulunduğu için veteriner silinemez.";
        }

        if (await kullaniciYoneticisi.IsInRoleAsync(veteriner.Kullanici!, Roller.Yonetici))
        {
            return "Yönetici hesapları silinemez.";
        }

        await using var islem = await veriBaglami.Database.BeginTransactionAsync();
        var kullanici = veteriner.Kullanici!;
        veriBaglami.Veterinerler.Remove(veteriner);
        await veriBaglami.SaveChangesAsync();

        if (!(await kullaniciYoneticisi.DeleteAsync(kullanici)).Succeeded)
        {
            return "Kullanıcı hesabı silinemediği için işlem geri alındı.";
        }

        await islem.CommitAsync();
        fotograflar.Sil(veteriner.FotografYolu);
        return null;
    }

    public async Task<MusaitlikSayfaModeli?> MusaitlikSayfasiniGetirAsync(int veterinerId, int? duzenlenenId)
    {
        var veteriner = await veriBaglami.Veterinerler.AsNoTracking()
            .Include(veteriner => veteriner.Kullanici)
            .Include(veteriner => veteriner.Musaitlikler)
            .FirstOrDefaultAsync(veteriner => veteriner.Id == veterinerId);
        if (veteriner is null)
        {
            return null;
        }

        var ogeler = veteriner.Musaitlikler
            .OrderBy(veterinerMusaitligi => ((int)veterinerMusaitligi.Gun + 6) % 7).ThenBy(veterinerMusaitligi => veterinerMusaitligi.BaslangicZamani)
            .Select(veterinerMusaitligi => new MusaitlikFormModeli
            {
                Id = veterinerMusaitligi.Id,
                VeterinerId = veterinerMusaitligi.VeterinerId,
                Gun = veterinerMusaitligi.Gun,
                BaslangicZamani = veterinerMusaitligi.BaslangicZamani,
                BitisZamani = veterinerMusaitligi.BitisZamani
            })
            .ToList();

        var saatler = await veriBaglami.KlinikCalismaSaatleri.AsNoTracking().ToListAsync();

        return new MusaitlikSayfaModeli
        {
            VeterinerAdi = $"{veteriner.Kullanici!.Ad} {veteriner.Kullanici.Soyad}",
            Ogeler = ogeler,
            KlinikSaatleri = saatler.OrderBy(klinikCalismaSaati => ((int)klinikCalismaSaati.Gun + 6) % 7)
                .Select(klinikCalismaSaati => new CalismaSaatiGorunumModeli(klinikCalismaSaati.Gun, klinikCalismaSaati.AcilisSaati, klinikCalismaSaati.KapanisSaati, klinikCalismaSaati.KapaliMi))
                .ToList(),
            Form = ogeler.FirstOrDefault(musaitlikFormModeli => musaitlikFormModeli.Id == duzenlenenId) ?? new MusaitlikFormModeli { VeterinerId = veteriner.Id }
        };
    }

    public async Task<string?> MusaitlikKaydetAsync(MusaitlikFormModeli model)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        if (ModelDogrulama.Kontrol(model) is { } dogrulamaHatasi)
        {
            return dogrulamaHatasi;
        }

        await using var islem = await veriBaglami.Database.BeginTransactionAsync();
        if (!await veriBaglami.Veterinerler.AnyAsync(veteriner => veteriner.Id == model.VeterinerId))
        {
            return "Veteriner bulunamadı.";
        }

        if (model.Gun is not { } gun || !Enum.IsDefined(gun) || model.BaslangicZamani is not { } baslangic ||
            model.BitisZamani is not { } bitis || bitis <= baslangic)
        {
            return "Geçerli bir gün ve bitişi başlangıçtan sonra olan saat aralığı giriniz.";
        }

        var gunAdi = CultureInfo.GetCultureInfo("tr-TR").DateTimeFormat.GetDayName(gun);

        var klinikSaati = await veriBaglami.KlinikCalismaSaatleri.FirstOrDefaultAsync(klinikCalismaSaati => klinikCalismaSaati.Gun == gun);
        if (klinikSaati is null || klinikSaati.KapaliMi || klinikSaati.AcilisSaati is null || klinikSaati.KapanisSaati is null)
        {
            return $"Klinik {gunAdi} günü kapalı.";
        }

        if (baslangic < klinikSaati.AcilisSaati || bitis > klinikSaati.KapanisSaati)
        {
            return $"Müsaitlik klinik saatleri içinde olmalıdır ({klinikSaati.AcilisSaati:HH\\:mm} - {klinikSaati.KapanisSaati:HH\\:mm}).";
        }

        var ayniGun = await veriBaglami.VeterinerMusaitlikleri
            .Where(veterinerMusaitligi => veterinerMusaitligi.VeterinerId == model.VeterinerId && veterinerMusaitligi.Gun == gun && veterinerMusaitligi.Id != model.Id)
            .ToListAsync();
        if (ayniGun.Any(veterinerMusaitligi => baslangic < veterinerMusaitligi.BitisZamani && bitis > veterinerMusaitligi.BaslangicZamani))
        {
            return "Bu saat aralığı aynı gündeki başka bir müsaitlikle çakışıyor.";
        }

        var oge = model.Id == 0
            ? new VeterinerMusaitligi { VeterinerId = model.VeterinerId }
            : await veriBaglami.VeterinerMusaitlikleri
                .FirstOrDefaultAsync(veterinerMusaitligi => veterinerMusaitligi.Id == model.Id && veterinerMusaitligi.VeterinerId == model.VeterinerId);
        if (oge is null)
        {
            return "Müsaitlik kaydı bulunamadı.";
        }

        // Düzenlemede eski aralıkta kalan ve yeni aralığın dışına çıkan gelecek randevular korunur.
        if (model.Id != 0)
        {
            var etkilenen = (await GelecekRandevularAsync(oge.VeterinerId, oge.Gun, oge.BaslangicZamani, oge.BitisZamani))
                .Where(randevu => oge.Gun != gun || TimeOnly.FromDateTime(randevu.BaslangicZamani) < baslangic || TimeOnly.FromDateTime(randevu.BitisZamani) > bitis);
            if (etkilenen.Any())
            {
                return "Bu müsaitlik aralığında gelecek randevular bulunduğu için değiştirilemez. Önce randevuları iptal edin veya taşıyın.";
            }
        }

        oge.Gun = gun;
        oge.BaslangicZamani = baslangic;
        oge.BitisZamani = bitis;
        if (model.Id == 0)
        {
            veriBaglami.VeterinerMusaitlikleri.Add(oge);
        }

        await veriBaglami.SaveChangesAsync();
        await islem.CommitAsync();
        return null;
    }

    public async Task<string?> MusaitlikSilAsync(int veterinerId, int id)
    {
        if (yetki.Kontrol() is { } reddedilen)
        {
            return reddedilen;
        }

        await using var islem = await veriBaglami.Database.BeginTransactionAsync();
        var oge = await veriBaglami.VeterinerMusaitlikleri
            .FirstOrDefaultAsync(veterinerMusaitligi => veterinerMusaitligi.Id == id && veterinerMusaitligi.VeterinerId == veterinerId);
        if (oge is null)
        {
            return "Müsaitlik kaydı bulunamadı.";
        }

        if ((await GelecekRandevularAsync(veterinerId, oge.Gun, oge.BaslangicZamani, oge.BitisZamani)).Count > 0)
        {
            return "Bu müsaitlik aralığında gelecek randevular bulunduğu için silinemez. Önce randevuları iptal edin veya taşıyın.";
        }

        veriBaglami.VeterinerMusaitlikleri.Remove(oge);
        await veriBaglami.SaveChangesAsync();
        await islem.CommitAsync();
        return null;
    }

    // Verilen gün ve saat aralığına düşen, henüz gerçekleşmemiş bekleyen/onaylı randevular.
    private async Task<List<Randevu>> GelecekRandevularAsync(int veterinerId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis)
    {
        var simdi = DateTime.Now;
        var yaklasanlar = await veriBaglami.Randevular.AsNoTracking()
            .Where(randevu => randevu.VeterinerId == veterinerId && randevu.BitisZamani > simdi &&
                        (randevu.Durum == RandevuDurumu.Beklemede || randevu.Durum == RandevuDurumu.Onaylandi))
            .ToListAsync();

        return yaklasanlar
            .Where(randevu => randevu.BaslangicZamani.DayOfWeek == gun &&
                        TimeOnly.FromDateTime(randevu.BaslangicZamani) < bitis && TimeOnly.FromDateTime(randevu.BitisZamani) > baslangic)
            .ToList();
    }

    private Task<Veteriner?> YukleAsync(int id) => veriBaglami.Veterinerler
        .Include(veteriner => veteriner.Kullanici)
        .Include(veteriner => veteriner.Uzmanliklar)
        .Include(veteriner => veteriner.VeterinerHizmetleri)
        .FirstOrDefaultAsync(veteriner => veteriner.Id == id);

    private async Task SecimleriAyarlaAsync(Veteriner veteriner, VeterinerFormModeli model)
    {
        var uzmanliklar = await veriBaglami.Uzmanliklar.Where(uzmanlik => model.UzmanlikIdleri.Contains(uzmanlik.Id)).ToListAsync();
        veteriner.Uzmanliklar.Clear();
        foreach (var uzmanlik in uzmanliklar)
        {
            veteriner.Uzmanliklar.Add(uzmanlik);
        }

        var hizmetIdleri = await veriBaglami.KlinikHizmetleri.Where(klinikHizmeti => model.HizmetIdleri.Contains(klinikHizmeti.Id))
            .Select(klinikHizmeti => klinikHizmeti.Id).ToListAsync();
        foreach (var baglanti in veteriner.VeterinerHizmetleri.Where(veterinerHizmeti => !hizmetIdleri.Contains(veterinerHizmeti.KlinikHizmetiId)).ToList())
        {
            veteriner.VeterinerHizmetleri.Remove(baglanti);
        }

        foreach (var hizmetId in hizmetIdleri.Where(id => veteriner.VeterinerHizmetleri.All(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId != id)))
        {
            veteriner.VeterinerHizmetleri.Add(new VeterinerHizmeti { KlinikHizmetiId = hizmetId });
        }
    }
}
