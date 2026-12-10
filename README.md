# Vet Clinic System

**Öğrenci Adı Soyadı / Numarası:** Yunus Emre Kurnalı - G231210033  
**Grup Arkadaşı:** Hasan Yahya Araboğa - B241210552  
**Ders Grubu:** 2/A  
**GitHub Bağlantısı:** https://github.com/RoyalElfen/Vet_Clinic_System

## Proje Hakkında
**VetClinicSystem**, ASP.NET Core MVC (.NET 10 LTS), Entity Framework Core (SQLite), ASP.NET Core Identity ve **Model Context Protocol (MCP)** kullanılarak geliştirilmiş kapsamlı bir **Veteriner Kliniği Randevu ve Hasta Takip Sistemi**dir.

---

## Proje Özellikleri

### Ziyaretçi (Giriş Yapmamış Kullanıcı)
- Veritabanından dinamik olarak çekilen klinik iletişim bilgileri ve çalışma saatlerini içeren karşılama ekranı.
- Klinikte sunulan hizmetlerin (süre ve ücret bilgileriyle) ve uzman veteriner hekimlerin çalışma saatleriyle görüntülenmesi.
- Kayıt olma ekranından hesap oluşturulduğunda otomatik olarak **`Customer`** (Hasta Sahibi) rolüne atanma ve anında oturum açma.

### Müşteri (`Customer`) Rolü
- **Rol Bazlı Kontrol Paneli:** Kayıtlı evcil hayvan sayısı, yaklaşan randevular ve 30 gün içindeki/gecikmiş aşı hatırlatmaları.
- **Evcil Hayvan Yönetimi:** Fotoğraf yükleme destekli (`.jpg`, `.jpeg`, `.png`, `.webp`, maks. 2 MB) hayvan ekleme, düzenleme, silme ve yaş hesaplamalı detay görüntüleme (sıkı sahiplik kontrolü ile).
- **Aşı Takibi (`VaccinationRecord`):** Evcil hayvanlara aşı kaydı ekleme/silme ve sonraki doz tarihine göre görsel durum rozetleri (`Güncel`, `Yaklaşıyor`, `Süresi Geçti`).
- **Online Randevu Alma:** Hizmet seçimine göre o hizmeti verebilen veterinerlerin dinamik filtrelenmesi, seçilen tarihte hekimin çalışma saatleri ve mevcut randevularına göre çakışmayan uygun saat dilimlerinin (`fetch` / JSON) listelenmesi.

### Veteriner Hekim (`Veterinarian`) Rolü
- **Hekim Kontrol Paneli:** Onay bekleyen, bugünkü ve yaklaşan randevu sayıları ile son randevuların özeti.
- **Randevu ve Muayene Yönetimi:** Yalnızca kendisine atanmış randevuları görüntüleme, talepleri **Onaylama** (`Approved`) veya **Reddetme** (`Rejected`), onaylı randevuları **Hekim Muayene Notu** ekleyerek **Tamamlama** (`Completed`).

### Yönetici (`Admin`) Rolü
- **Yönetici Kontrol Paneli:** Toplam hizmet, veteriner, kayıtlı evcil hayvan ve durumlarına göre randevu istatistikleri.
- **Klinik Yönetimi:** Klinik adı, adresi, telefonu ve açılış/kapanış saatlerini güncelleme.
- **Hizmet Yönetimi:** Hizmet ekleme, düzenleme ve silme (aktif/geçmiş randevusu bulunan hizmetler için silme koruması).
- **Veteriner ve Mesai Yönetimi:** Veteriner hekimlerin uzmanlık alanlarını, çoka-çok (`Many-to-Many`) hizmet eşleşmelerini ve haftalık çalışma gün/saatlerini (`VeterinarianAvailability`) çakışma kontrolüyle yönetme.
- **Tüm Randevular:** Klinik genelindeki tüm randevuları duruma göre filtreleme ve yönetme.

---

## Kullanılan Teknolojiler ve Mimari

- **Platform & Çatı:** .NET 10 LTS, ASP.NET Core MVC & Razor Pages
- **Veritabanı & ORM:** Entity Framework Core `10.0.13`, SQLite (`app.db`)
- **Kimlik Doğrulama & Yetkilendirme:** ASP.NET Core Identity (`ApplicationUser`, Rol tabanlı yetkilendirme: `Admin`, `Veterinarian`, `Customer`, Anti-Forgery koruması)
- **Önyüz (Frontend):** Bootstrap 5, petrol yeşili / teal klinik teması, jQuery Validation (istemci + sunucu tarafı doğrulama), Fetch API
- **Yapay Zeka Entegrasyonu:** `ModelContextProtocol.AspNetCore` (`2.4.1`) ile Streamable HTTP MCP Sunucusu
- **Katmanlı Proje Yapısı:**
  - `Models/`: Veritabanı varlık sınıfları (`ApplicationUser`, `Clinic`, `Service`, `Veterinarian`, `VeterinarianAvailability`, `Pet`, `VaccinationRecord`, `Appointment`, `AppointmentStatus`)
  - `Data/`: `ApplicationDbContext`, EF Core Migrations ve idempotent `DbInitializer` (Seed Data)
  - `DTOs/`: Veri transfer modelleri ve standart `ServiceResult` / `ServiceResult<T>` sarmalayıcıları
  - `Services/`: İş kuralları ve çakışma/sahiplik kontrolleri (`ClinicService`, `PetService`, `AppointmentService`)
  - `ViewModels/`: Ekranlara özel form ve görünüm modelleri
  - `Controllers/` & `Views/`: Rol bazlı MVC denetleyicileri ve Türkçe Razor arayüzleri
  - `McpTools/`: Yapay zeka istemcileri için MCP araçları (`ClinicMcpTools`)

---

## Kurulum ve Çalıştırma Adımları

1. Depoyu klonlayın ve proje dizinine geçin:
   ```bash
   git clone https://github.com/RoyalElfen/Vet_Clinic_System.git
   cd Vet_Clinic_System/VetClinicSystem
   ```

2. Veritabanı şemasını oluşturun / güncelleyin (uygulama ilk açılışta `DbInitializer` üzerinden otomatik `MigrateAsync` ve örnek veri yüklemesi de yapmaktadır):
   ```bash
   dotnet ef database update
   ```

3. Projeyi derleyin ve çalıştırın:
   ```bash
   dotnet build
   dotnet run
   ```

4. Tarayıcıdan konsolda belirtilen adrese (örn. `https://localhost:7140` veya `http://localhost:5105`) gidin.

---

## Hazır Test Hesapları

Uygulama ilk çalıştırıldığında `DbInitializer` tarafından aşağıdaki roller, test kullanıcıları ve örnek klinik/hizmet/veteriner/hayvan verileri otomatik olarak oluşturulur:

| Rol | Ad Soyad | E-posta | Şifre | Açıklama |
| :--- | :--- | :--- | :--- | :--- |
| **Admin** | Sistem Yöneticisi | `admin@vetclinic.com` | `Admin123!` | Klinik, hizmet, veteriner ve tüm randevuların yönetimi |
| **Veterinarian** | Dr. Ayşe Yılmaz | `dr.ayse@vetclinic.com` | `Vet123!` | İç Hastalıkları ve Aşılama (Pzt–Cum 09:00–17:00) |
| **Veterinarian** | Dr. Mehmet Kaya | `dr.mehmet@vetclinic.com` | `Vet123!` | Cerrahi ve Ortopedi (Pzt–Cum 10:00–18:00) |
| **Customer** | Ahmet Demir | `musteri@vetclinic.com` | `User123!` | Örnek evcil hayvan (`Pamuk`) ve aşı kaydı tanımlı müşteri |

---

## Model Context Protocol (MCP) Entegrasyonu

Uygulama çalışırken aynı host üzerinde **`/mcp`** adresinden Streamable HTTP tabanlı bir MCP sunucusu yayınlanır (örn. `http://localhost:5105/mcp`). MCP destekli yapay zeka istemcileri bu endpoint'e bağlanarak aşağıdaki salt-okunur (`ReadOnly`) klinik araçlarını kullanabilir:

| Araç Adı (`Tool`) | Parametreler | Açıklama |
| :--- | :--- | :--- |
| `GetClinicInfoAndServices` | *(yok)* | Klinik iletişim bilgilerini, açılış/kapanış saatlerini ve tüm hizmetleri (Id, ad, açıklama, süre, ücret) döndürür. |
| `GetVeterinarians` | *(yok)* | Veteriner hekimleri; Id, ad soyad, uzmanlık alanı, verdikleri hizmetler ve haftalık çalışma saatleriyle listeler. |
| `GetAvailableAppointmentSlots` | `veterinarianId` (`int`), `serviceId` (`int`), `date` (`string`, `yyyy-MM-dd`) | Belirtilen veteriner, hizmet ve tarih için uygun/dolu randevu saat dilimlerini hesaplar. |
| `GetAppointmentsByDate` | `date` (`string`, `yyyy-MM-dd`), `veterinarianId` (`int?`, opsiyonel) | Verilen tarihteki randevu özetlerini (hasta, sahip, hekim, hizmet, saat aralığı, durum ve muayene notu) döndürür. |
| `GetPetVaccinationSummary` | `petName` (`string`) | Hayvan adına göre kayıtlı hayvanları, yapılan aşıları ve yaklaşan/gecikmiş sonraki doz tarihlerini özetler. |
