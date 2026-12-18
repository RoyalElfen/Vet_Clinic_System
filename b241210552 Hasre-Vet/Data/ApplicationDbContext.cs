using HasreVet.Modeller;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HasreVet.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> secenekler)
    : IdentityDbContext<ApplicationUser>(secenekler)
{
    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<KlinikCalismaSaati> KlinikCalismaSaatleri => Set<KlinikCalismaSaati>();
    public DbSet<KlinikHizmeti> KlinikHizmetleri => Set<KlinikHizmeti>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();
    public DbSet<VeterinerHizmeti> VeterinerHizmetleri => Set<VeterinerHizmeti>();
    public DbSet<VeterinerMusaitligi> VeterinerMusaitlikleri => Set<VeterinerMusaitligi>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<MuayeneNotu> MuayeneNotlari => Set<MuayeneNotu>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        TabloVeSutunAdlariniKoru(builder);

        // VERİTABANI İLİŞKİLERİ (EF Core Fluent API):
        // Klinik 1-N ÇalışmaSaati, Veteriner 1-N Müsaitlik, Veteriner N-N Hizmet (VeterinerHizmeti ara tablosu), Veteriner N-N Uzmanlık,
        // Üye (ApplicationUser) 1-N EvcilHayvan, EvcilHayvan 1-N AşıKaydı ve Randevu, Randevu 1-N MuayeneNotu.
        // Cascade: ana kayıt silinince bağlı kayıtlar da silinir. Restrict: bağlı kayıt varsa silmeye izin verilmez.
        builder.Entity<KlinikCalismaSaati>(varlik =>
        {
            varlik.HasOne(klinikCalismaSaati => klinikCalismaSaati.Klinik).WithMany(klinik => klinik.CalismaSaatleri)
                .HasForeignKey(klinikCalismaSaati => klinikCalismaSaati.KlinikId).OnDelete(DeleteBehavior.Cascade);
            varlik.HasIndex(klinikCalismaSaati => new { klinikCalismaSaati.KlinikId, klinikCalismaSaati.Gun }).IsUnique();
        });

        builder.Entity<KlinikHizmeti>(varlik =>
        {
            varlik.Property(klinikHizmeti => klinikHizmeti.Ucret).HasPrecision(10, 2);
            varlik.HasIndex(klinikHizmeti => klinikHizmeti.Ad).IsUnique();
        });

        builder.Entity<Veteriner>(varlik =>
        {
            varlik.HasOne(veteriner => veteriner.Kullanici).WithOne()
                .HasForeignKey<Veteriner>(veteriner => veteriner.KullaniciId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Uzmanlik>().HasIndex(uzmanlik => uzmanlik.Ad).IsUnique();

        builder.Entity<VeterinerHizmeti>(varlik =>
        {
            varlik.HasKey(veterinerHizmeti => new { veterinerHizmeti.VeterinerId, veterinerHizmeti.KlinikHizmetiId });
            varlik.HasOne(veterinerHizmeti => veterinerHizmeti.Veteriner).WithMany(veteriner => veteriner.VeterinerHizmetleri)
                .HasForeignKey(veterinerHizmeti => veterinerHizmeti.VeterinerId).OnDelete(DeleteBehavior.Cascade);
            varlik.HasOne(veterinerHizmeti => veterinerHizmeti.KlinikHizmeti).WithMany(klinikHizmeti => klinikHizmeti.VeterinerHizmetleri)
                .HasForeignKey(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<VeterinerMusaitligi>(varlik =>
        {
            varlik.HasOne(veterinerMusaitligi => veterinerMusaitligi.Veteriner).WithMany(veteriner => veteriner.Musaitlikler)
                .HasForeignKey(veterinerMusaitligi => veterinerMusaitligi.VeterinerId).OnDelete(DeleteBehavior.Cascade);
            varlik.HasIndex(veterinerMusaitligi => new { veterinerMusaitligi.VeterinerId, veterinerMusaitligi.Gun, veterinerMusaitligi.BaslangicZamani }).IsUnique();
        });

        builder.Entity<EvcilHayvan>(varlik =>
        {
            varlik.HasOne(evcilHayvan => evcilHayvan.Sahip).WithMany(u => u.EvcilHayvanlar)
                .HasForeignKey(evcilHayvan => evcilHayvan.SahipId).OnDelete(DeleteBehavior.Restrict);
            varlik.Property(evcilHayvan => evcilHayvan.Agirlik).HasPrecision(6, 2);
        });

        builder.Entity<AsiKaydi>(varlik =>
        {
            varlik.HasOne(asiKaydi => asiKaydi.EvcilHayvan).WithMany(evcilHayvan => evcilHayvan.AsiKayitlari)
                .HasForeignKey(asiKaydi => asiKaydi.EvcilHayvanId).OnDelete(DeleteBehavior.Cascade);
            varlik.HasIndex(asiKaydi => new { asiKaydi.EvcilHayvanId, asiKaydi.UygulamaTarihi });
            varlik.HasIndex(asiKaydi => asiKaydi.SonrakiDozTarihi);
        });

        // Randevu geçmişi korunur: ilişkili kayıtlar silinemez (Restrict).
        builder.Entity<Randevu>(varlik =>
        {
            varlik.HasOne(randevu => randevu.EvcilHayvan).WithMany(evcilHayvan => evcilHayvan.Randevular)
                .HasForeignKey(randevu => randevu.EvcilHayvanId).OnDelete(DeleteBehavior.Restrict);
            varlik.HasOne(randevu => randevu.Veteriner).WithMany(veteriner => veteriner.Randevular)
                .HasForeignKey(randevu => randevu.VeterinerId).OnDelete(DeleteBehavior.Restrict);
            varlik.HasOne(randevu => randevu.KlinikHizmeti).WithMany(klinikHizmeti => klinikHizmeti.Randevular)
                .HasForeignKey(randevu => randevu.KlinikHizmetiId).OnDelete(DeleteBehavior.Restrict);
            varlik.Property(randevu => randevu.Ucret).HasPrecision(10, 2);
            varlik.HasIndex(randevu => new { randevu.VeterinerId, randevu.BaslangicZamani });
            varlik.HasIndex(randevu => new { randevu.EvcilHayvanId, randevu.BaslangicZamani });
            varlik.HasIndex(randevu => randevu.Durum);
        });

        builder.Entity<MuayeneNotu>()
            .HasOne(muayeneNotu => muayeneNotu.Randevu).WithMany(randevu => randevu.MuayeneNotlari)
            .HasForeignKey(muayeneNotu => muayeneNotu.RandevuId).OnDelete(DeleteBehavior.Restrict);
    }

    // Sınıf ve özellik adları Türkçeleşse de tablo/sütun adları ilk migration'daki gibi kalır.
    // Böylece mevcut veritabanı ve migration geçmişi bozulmaz.
    private static void TabloVeSutunAdlariniKoru(ModelBuilder olusturucu)
    {
        olusturucu.Entity<ApplicationUser>(e =>
        {
            e.Property(x => x.Ad).HasColumnName("FirstName");
            e.Property(x => x.Soyad).HasColumnName("LastName");
        });

        olusturucu.Entity<Randevu>(e =>
        {
            e.ToTable("Appointments");
            e.Property(randevu => randevu.Id).HasColumnName("Id");
            e.Property(randevu => randevu.SureDakika).HasColumnName("DurationMinutes");
            e.Property(randevu => randevu.BitisZamani).HasColumnName("EndTime");
            e.Property(randevu => randevu.EvcilHayvanId).HasColumnName("PetId");
            e.Property(randevu => randevu.Ucret).HasColumnName("Price");
            e.Property(randevu => randevu.BaslangicZamani).HasColumnName("StartTime");
            e.Property(randevu => randevu.Durum).HasColumnName("Status");
            e.Property(randevu => randevu.VeterinerId).HasColumnName("VeterinarianId");
            e.Property(randevu => randevu.KlinikHizmetiId).HasColumnName("VeterinaryServiceId");
        });

        olusturucu.Entity<Klinik>(e =>
        {
            e.ToTable("Clinics");
            e.Property(klinik => klinik.Id).HasColumnName("Id");
            e.Property(klinik => klinik.Adres).HasColumnName("Address");
            e.Property(klinik => klinik.Ad).HasColumnName("Name");
            e.Property(klinik => klinik.Telefon).HasColumnName("Phone");
        });

        olusturucu.Entity<KlinikCalismaSaati>(e =>
        {
            e.ToTable("ClinicWorkingHours");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.Id).HasColumnName("Id");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.KlinikId).HasColumnName("ClinicId");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.KapanisSaati).HasColumnName("ClosingTime");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.Gun).HasColumnName("DayOfWeek");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.KapaliMi).HasColumnName("IsClosed");
            e.Property(klinikCalismaSaati => klinikCalismaSaati.AcilisSaati).HasColumnName("OpeningTime");
        });

        olusturucu.Entity<MuayeneNotu>(e =>
        {
            e.ToTable("ExaminationNotes");
            e.Property(muayeneNotu => muayeneNotu.Id).HasColumnName("Id");
            e.Property(muayeneNotu => muayeneNotu.RandevuId).HasColumnName("AppointmentId");
            e.Property(muayeneNotu => muayeneNotu.OlusturmaZamani).HasColumnName("CreatedAt");
            e.Property(muayeneNotu => muayeneNotu.NotMetni).HasColumnName("Note");
        });

        olusturucu.Entity<EvcilHayvan>(e =>
        {
            e.ToTable("Pets");
            e.Property(evcilHayvan => evcilHayvan.Id).HasColumnName("Id");
            e.Property(evcilHayvan => evcilHayvan.DogumTarihi).HasColumnName("BirthDate");
            e.Property(evcilHayvan => evcilHayvan.Irk).HasColumnName("Breed");
            e.Property(evcilHayvan => evcilHayvan.Ad).HasColumnName("Name");
            e.Property(evcilHayvan => evcilHayvan.SahipId).HasColumnName("OwnerId");
            e.Property(evcilHayvan => evcilHayvan.Tur).HasColumnName("Species");
            e.Property(evcilHayvan => evcilHayvan.Agirlik).HasColumnName("Weight");
        });

        olusturucu.Entity<Uzmanlik>(e =>
        {
            e.ToTable("Specialties");
            e.Property(uzmanlik => uzmanlik.Id).HasColumnName("Id");
            e.Property(uzmanlik => uzmanlik.Ad).HasColumnName("Name");
        });

        olusturucu.Entity<AsiKaydi>(e =>
        {
            e.ToTable("Vaccinations");
            e.Property(asiKaydi => asiKaydi.Id).HasColumnName("Id");
            e.Property(asiKaydi => asiKaydi.UygulamaTarihi).HasColumnName("AppliedDate");
            e.Property(asiKaydi => asiKaydi.SonrakiDozTarihi).HasColumnName("NextDoseDate");
            e.Property(asiKaydi => asiKaydi.EvcilHayvanId).HasColumnName("PetId");
            e.Property(asiKaydi => asiKaydi.AsiAdi).HasColumnName("VaccineName");
        });

        olusturucu.Entity<Veteriner>(e =>
        {
            e.ToTable("Veterinarians");
            e.Property(veteriner => veteriner.Id).HasColumnName("Id");
            e.Property(veteriner => veteriner.FotografYolu).HasColumnName("PhotoPath");
            e.Property(veteriner => veteriner.KullaniciId).HasColumnName("UserId");
        });

        olusturucu.Entity<VeterinerMusaitligi>(e =>
        {
            e.ToTable("VeterinarianAvailabilities");
            e.Property(veterinerMusaitligi => veterinerMusaitligi.Id).HasColumnName("Id");
            e.Property(veterinerMusaitligi => veterinerMusaitligi.Gun).HasColumnName("DayOfWeek");
            e.Property(veterinerMusaitligi => veterinerMusaitligi.BitisZamani).HasColumnName("EndTime");
            e.Property(veterinerMusaitligi => veterinerMusaitligi.BaslangicZamani).HasColumnName("StartTime");
            e.Property(veterinerMusaitligi => veterinerMusaitligi.VeterinerId).HasColumnName("VeterinarianId");
        });

        olusturucu.Entity<VeterinerHizmeti>(e =>
        {
            e.ToTable("VeterinarianServices");
            e.Property(veterinerHizmeti => veterinerHizmeti.VeterinerId).HasColumnName("VeterinarianId");
            e.Property(veterinerHizmeti => veterinerHizmeti.KlinikHizmetiId).HasColumnName("VeterinaryServiceId");
        });

        olusturucu.Entity<KlinikHizmeti>(e =>
        {
            e.ToTable("VeterinaryServices");
            e.Property(klinikHizmeti => klinikHizmeti.Id).HasColumnName("Id");
            e.Property(klinikHizmeti => klinikHizmeti.Aciklama).HasColumnName("Description");
            e.Property(klinikHizmeti => klinikHizmeti.SureDakika).HasColumnName("DurationMinutes");
            e.Property(klinikHizmeti => klinikHizmeti.Ad).HasColumnName("Name");
            e.Property(klinikHizmeti => klinikHizmeti.Ucret).HasColumnName("Price");
        });



        // Uzmanlık - Veteriner çoktan çoğa bağlantı tablosu
        olusturucu.Entity<Veteriner>().HasMany(veteriner => veteriner.Uzmanliklar).WithMany(uzmanlik => uzmanlik.Veterinerler)
            .UsingEntity("SpecialtyVeterinarian",
                sag => sag.HasOne(typeof(Uzmanlik)).WithMany().HasForeignKey("SpecialtiesId"),
                sol => sol.HasOne(typeof(Veteriner)).WithMany().HasForeignKey("VeterinariansId"));
    }}


