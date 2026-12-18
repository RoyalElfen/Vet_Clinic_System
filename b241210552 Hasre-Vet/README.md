# Hasre Vet – Veteriner Kliniği Randevu ve Hasta Takip Sistemi

**Öğrenci Numarası:** B241210552  
**Ad Soyad:** Hasan Yahya Araboğa  
**Ders Grubu:** 1.A Grubu  
**GitHub Bağlantısı:** [https://github.com/RoyalElfen/Vet_Clinic_System](https://github.com/RoyalElfen/Vet_Clinic_System)  
**Proje Klasörü:** [b241210552 Hasre-Vet](https://github.com/RoyalElfen/Vet_Clinic_System/tree/main/b241210552%20Hasre-Vet)

Sakarya Üniversitesi  
Web Programlama Dersi  
2026-2027 Güz Dönemi

---

## İçindekiler

1. [Projenin Tanımı](#1-projenin-tanımı)
2. [Projenin Amacı ve Kapsamı](#2-projenin-amacı-ve-kapsamı)
3. [Kullanılan Teknolojiler ve Kullanım Amaçları](#3-kullanılan-teknolojiler-ve-kullanım-amaçları)
4. [Sistem Mimarisi ve MVC Yapısı](#4-sistem-mimarisi-ve-mvc-yapısı)
5. [Proje Klasör Yapısı](#5-proje-klasör-yapısı)
6. [Kullanıcı Rolleri ve Yetkilendirme](#6-kullanıcı-rolleri-ve-yetkilendirme)
7. [Veritabanı Tasarımı](#7-veritabanı-tasarımı)
8. [Uygulama Modülleri](#8-uygulama-modülleri)
9. [Randevu Çakışma Algoritması ve İş Kuralları](#9-randevu-çakışma-algoritması-ve-iş-kuralları)
10. [REST API Entegrasyonu](#10-rest-api-entegrasyonu)
11. [MCP Entegrasyonu](#11-mcp-entegrasyonu)
12. [Hasre AI Yapay Zekâ Asistanı](#12-hasre-ai-yapay-zekâ-asistanı)
13. [Güvenlik ve Veri Doğrulama](#13-güvenlik-ve-veri-doğrulama)
14. [Uygulama Ekran Görüntüleri](#14-uygulama-ekran-görüntüleri)
15. [Testler ve Doğrulama](#15-testler-ve-doğrulama)
16. [Kurulum ve Çalıştırma](#16-kurulum-ve-çalıştırma)
17. [Sonuç ve Değerlendirme](#17-sonuç-ve-değerlendirme)
18. [Kaynakça ve Görsel Kaynakları](#18-kaynakça-ve-görsel-kaynakları)

---

## 1. Projenin Tanımı

Hasre Vet, tek bir veteriner kliniği için geliştirilmiş bir randevu ve hasta takip sistemidir. Uygulama ASP.NET Core MVC (.NET 10) ile yazılmıştır ve veriler SQLite veritabanında tutulur. Kullanıcı girişi ve rol yönetimi ASP.NET Core Identity ile yapılır.

Sistemde üç rol vardır: **Admin**, **Veteriner** ve **Üye**. Üye, kendi evcil hayvanlarını kaydeder, aşı geçmişini görür ve randevu alır. Veteriner, kendisine ait randevuları yönetir ve muayene notu yazar. Admin ise klinik bilgilerini, hizmetleri, uzmanlıkları ve veteriner hesaplarını yönetir.

Aynı iş kuralları üç farklı arayüzden kullanılır: web arayüzü (MVC), REST API ve MCP (Model Context Protocol) sunucusu. Üçü de `Servisler/` klasöründeki ortak servis katmanını çağırır. Ayrıca üyelere özel, yerel çalışan bir yapay zekâ asistanı (Hasre AI) bulunur.

## 2. Projenin Amacı ve Kapsamı

**Amaç:** Bir veteriner kliniğinde telefonla yürütülen randevu ve kayıt işlerini web üzerinden, çakışmasız ve yetkiye uygun biçimde yönetmek; aynı zamanda ders kapsamında MVC, Entity Framework Core, Identity, REST API ve MCP konularını tek bir uygulamada göstermektir.

**Kapsam:**

- Tek klinik mimarisi (randevu kayıtlarında klinik alanı yoktur; klinik tek kayıttır).
- Rol bazlı panel ve yetkilendirme.
- Temel varlıklarda (hizmet, uzmanlık, veteriner, evcil hayvan, aşı kaydı, randevu) ekleme, listeleme, düzenleme ve silme işlemleri.
- Randevu çakışma denetimi, klinik çalışma saati ve veteriner müsaitliği kontrolü.
- İstemci ve sunucu taraflı doğrulama.
- REST API ile veri sorgulama ve altı MCP aracıyla işlem yapma.
- Yerel yapay zekâ modeliyle çalışan sohbet asistanı.

**Kapsam dışı:** Çok şubeli klinik, ödeme, e-posta/SMS bildirimi ve mobil uygulama.

## 3. Kullanılan Teknolojiler ve Kullanım Amaçları

| Teknoloji | Kullanım amacı |
|---|---|
| ASP.NET Core MVC (.NET 10, C#) | Web uygulaması, controller ve Razor view yapısı |
| Entity Framework Core 10 (Code First, Migration, LINQ) | Veritabanı erişimi, şema yönetimi ve sorgular |
| SQLite | Dosya tabanlı, kurulum gerektirmeyen veritabanı (`app.db`) |
| ASP.NET Core Identity | Kayıt, giriş, parola saklama, rol yönetimi, hesap kilitleme |
| Bearer token (Identity) | MCP istemcileri için kısa ömürlü kimlik doğrulama |
| ModelContextProtocol.AspNetCore | MCP sunucusu ve MCP istemcisi (Hasre AI için) |
| Ollama + Qwen3 4B Instruct | Yerel çalışan dil modeli (Hasre AI) |
| Bootstrap 5, Bootstrap Icons | Duyarlı (responsive) arayüz ve simgeler |
| HTML5, CSS3, JavaScript, jQuery | Arayüz, form etkileşimi ve AJAX çağrıları |
| jQuery Validation + Unobtrusive | İstemci taraflı doğrulama |
| xUnit, Microsoft.AspNetCore.TestHost | Birim ve entegrasyon testleri |
| Playwright for .NET | Tarayıcı üzerinden uçtan uca (E2E) testler |

Yazı tipleri: başlıklarda Playfair Display, gövde metninde Manrope. Renkler `wwwroot/css/site.css` içindeki `--hv-*` değişkenlerinden gelir.

## 4. Sistem Mimarisi ve MVC Yapısı

Uygulama katmanlı bir MVC yapısındadır:

```mermaid
flowchart LR
    T[Tarayıcı] --> C[MVC Controller'lar]
    T --> A[REST API Controller'ları]
    M[MCP İstemcisi] --> S[MCP Sunucusu /mcp]
    A --> H[Hasre AI]
    H --> S
    C --> SV["Servis katmanı (Servisler/)"]
    A --> SV
    S --> SV
    SV --> DB[(SQLite - EF Core)]
    H --> O[Ollama - Qwen3 4B]
```

- **Model (`Modeller/`):** Veritabanı varlıkları ve doğrulama öznitelikleri (`Randevu`, `EvcilHayvan`, `AsiKaydi` vb.).
- **View (`Views/`):** Razor sayfaları. Rol bazlı paneller ayrı controller ve view klasörlerindedir. Yönetim sayfaları ortak `_YoneticiDuzeni` düzenini kullanır.
- **Controller (`Controllers/`):** HTTP isteğini alır, servis katmanını çağırır, view veya JSON döndürür. İş kuralı controller içinde yazılmaz.
- **ViewModel (`GorunumModelleri/`):** Form ve sayfa modelleri ile REST/MCP yanıt modelleri. Veritabanı varlıkları API üzerinden doğrudan dışarı verilmez.
- **Servis katmanı (`Servisler/`):** Yetki kontrolü, doğrulama, çakışma denetimi ve veritabanı işlemleri burada yapılır. MVC, REST API ve MCP aynı servisleri kullandığı için kurallar tek yerde tutulur ve her arayüzde aynı sonucu verir.

Kodlardaki sınıf, metot ve değişken adları Türkçedir. Dışarıdan kullanıldığı için bazı adlar İngilizce bırakılmıştır: URL'ler (`/Appointments`, `/api/appointments` vb.), REST/MCP JSON alanları, MCP araç parametreleri, veritabanı tablo ve sütun adları, `ApplicationUser` ve `ApplicationDbContext`. Controller sınıfları Türkçe adlandırılmış, adresleri `[AdresAdi]` özniteliği (`Controllers/AdresAdiKurali.cs`) ile korunmuştur; eylem adları `[ActionName]` ile korunur.

Uygulama açılışında (`Program.cs`) veritabanı migration'ları uygulanır, roller ve parolası yapılandırılmışsa admin hesabı oluşturulur. Development ortamında örnek veriler eklenir.

## 5. Proje Klasör Yapısı

```text
Proje/
├── Controllers/            MVC ve REST API controller'ları, AdresAdiKurali
├── Modeller/               Veritabanı varlıkları (Randevu, EvcilHayvan, AsiKaydi, ...)
├── GorunumModelleri/       Form/sayfa modelleri ve API yanıt modelleri
├── Servisler/              Ortak iş mantığı (RandevuServisi, AsiServisi, ...)
│   └── Asistan/            Hasre AI: AsistanServisi, OllamaIstemcisi, McpAracIstemcisi
├── Mcp/                    MCP araçları (HasreVetMcpAraclari) ve uç noktalar
├── Data/                   ApplicationDbContext, BaslangicVerisi, DemoVeri, Migrations/
├── Views/                  Razor sayfaları (Shared/ ortak düzen ve parçalar)
├── wwwroot/                css, js, img, lib (Bootstrap, jQuery), uploads (yüklenen fotoğraflar)
├── Scripts/                Invoke-HasreVetMcp.ps1 (MCP komut satırı istemcisi)
├── Tests/
│   ├── HasreVet.Tests/     xUnit birim ve entegrasyon testleri
│   ├── HasreVet.E2E/       Playwright uçtan uca testleri
│   ├── McpClientChecks.ps1, Stage11StaticChecks.ps1, NoteClientValidationChecks.js
├── docs/screenshots/       Rapordaki ekran görüntüleri
├── Program.cs              Servis kayıtları ve uygulama hattı
├── appsettings.json        Bağlantı cümlesi ve Hasre AI ayarları
├── .mcp.json               MCP sunucusu bağlantı tanımı (token içermez)
└── HasreVet.csproj
```

## 6. Kullanıcı Rolleri ve Yetkilendirme

Rol adları `Roller` sınıfında tanımlıdır: `Admin`, `Veteriner`, `Üye`. Roller uygulama başlarken `BaslangicVerisi` ile oluşturulur.

| Rol | Nasıl oluşur | Yapabildikleri |
|---|---|---|
| Admin | Açılışta `Seed:StudentNumber` ve `Seed:AdminPassword` ayarlarından | Klinik, hizmet, uzmanlık ve veteriner yönetimi; tüm randevular; aşı yönetimi; istatistik |
| Veteriner | Admin panelinden hesap açılır | Yalnızca kendi randevularını görür; onaylar, reddeder, tamamlar; muayene notu yazar; hastalarının aşı kayıtlarını yönetir |
| Üye | Kayıt ekranından | Kendi evcil hayvanlarını, aşılarını ve randevularını yönetir; randevu alır, düzenler, iptal eder |

Yetkilendirme iki katmandadır:

1. **Controller düzeyinde:** `[Authorize(Roles = ...)]` ile sayfaya kimin girebileceği belirlenir. Örneğin `UyeController` yalnızca Üye rolüne, `VeterinerController` yalnızca Veteriner rolüne, bütün `Yonetici*` controller'ları (ortak `YoneticiTemelController`) yalnızca Admin rolüne açıktır.
2. **Servis düzeyinde:** Servisler oturumdaki kullanıcıyı `YetkiBilgisi` sınıfından okur ve her işlemde yeniden kontrol eder. Böylece URL veya kimlik değiştirilerek başkasının verisine ulaşılamaz. Örneğin `RandevuServisi.GorunurRandevular()` LINQ sorgusu kullanıcının rolüne göre süzülür: Admin hepsini, veteriner kendi randevularını, üye kendi hayvanlarının randevularını görür. Yetkisiz kayıt, "bulunamadı" gibi davranır ve bilgi sızdırmaz.

Kayıt ekranından açılan her hesap Üye rolündedir. Giriş denemelerinde başarısız deneme sayısı sınırlıdır (hesap kilitleme açıktır).

## 7. Veritabanı Tasarımı

Veritabanı EF Core Code First yaklaşımıyla oluşturulur. Şema `Data/Migrations/` klasöründeki üç migration ile kurulur. Sınıf adları Türkçe olsa da tablo ve sütun adları ilk migration'daki İngilizce adlarıyla korunmuştur (`ApplicationDbContext.TabloVeSutunAdlariniKoru`).

### 7.1 Tablolar

| Tablo | Sınıf | Açıklama |
|---|---|---|
| AspNetUsers | ApplicationUser | Identity kullanıcıları (`FirstName`, `LastName` alanlarıyla genişletilmiştir). Diğer Identity tabloları (roller, talepler vb.) standarttır. |
| Clinics | Klinik | Tek klinik kaydı: ad, adres, telefon |
| ClinicWorkingHours | KlinikCalismaSaati | Haftanın her günü için açılış/kapanış saati ve kapalı günü bilgisi |
| VeterinaryServices | KlinikHizmeti | Hizmet adı (benzersiz), açıklama, süre (dakika), ücret |
| Specialties | Uzmanlik | Uzmanlık adı (benzersiz) |
| Veterinarians | Veteriner | Veteriner profili; hesap (`UserId`) ve fotoğraf yolu |
| VeterinarianServices | VeterinerHizmeti | Veterinerin verdiği hizmetler (ara tablo) |
| VeterinarianAvailabilities | VeterinerMusaitligi | Veterinerin haftalık müsait saat blokları |
| SpecialtyVeterinarian | – | Veteriner–Uzmanlık çoktan çoğa ara tablosu |
| Pets | EvcilHayvan | Hayvan: sahip, ad, tür, ırk, doğum tarihi, kilo |
| Vaccinations | AsiKaydi | Aşı adı, uygulama tarihi, sonraki doz tarihi |
| Appointments | Randevu | Hayvan, veteriner, hizmet, başlangıç/bitiş, süre, ücret, durum |
| ExaminationNotes | MuayeneNotu | Randevuya bağlı veteriner notu |

Randevu kaydında süre ve ücret, randevu alındığı andaki hizmet değerinden kopyalanır; hizmet fiyatı sonradan değişse de eski randevunun tutarı değişmez. Randevu durumu sayısal olarak saklanır: Beklemede, Onaylandı, Reddedildi, Tamamlandı, İptal Edildi.

### 7.2 Anahtarlar ve ilişkiler

- Tüm tablolarda `Id` birincil anahtardır (Identity tablolarında metin, diğerlerinde tamsayı). `VeterinarianServices` tablosunun birincil anahtarı `(VeterinarianId, VeterinaryServiceId)` bileşik anahtarıdır; `SpecialtyVeterinarian` tablosununki `(SpecialtiesId, VeterinariansId)` çiftidir.
- **Bire bir:** `AspNetUsers` – `Veterinarians` (bir veteriner profili tek bir kullanıcı hesabına bağlıdır, `UserId` yabancı anahtarı).
- **Bire çok:** Kullanıcı → Pets; Clinics → ClinicWorkingHours; Veterinarians → VeterinarianAvailabilities; Pets → Vaccinations; Pets → Appointments; Veterinarians → Appointments; VeterinaryServices → Appointments; Appointments → ExaminationNotes.
- **Çoktan çoğa:** Veterinarians ↔ VeterinaryServices (`VeterinarianServices` ara tablosu, açık sınıfla) ve Veterinarians ↔ Specialties (`SpecialtyVeterinarian`, EF'nin otomatik ara tablosu).
- **Silme davranışı:** Aşı kayıtları, müsaitlik, çalışma saati ve veteriner–hizmet bağlantıları ana kayıtla birlikte silinir (Cascade). Randevu geçmişi korunur: bir hayvan, veteriner veya hizmetin randevusu varsa silinemez (Restrict). Muayene notu bulunan randevu silinemez.
- **Benzersiz indeksler:** hizmet adı, uzmanlık adı, `(ClinicId, DayOfWeek)` ve `(VeterinarianId, DayOfWeek, StartTime)`. Ayrıca randevu sorguları için `(VeterinarianId, StartTime)`, `(PetId, StartTime)` ve `Status` indeksleri vardır.

### 7.3 ER Diyagramı

Diyagramda veritabanındaki tablo ve sütun adları kullanılmıştır. Identity'nin yardımcı tabloları gösterilmemiştir.

```mermaid
erDiagram
    AspNetUsers ||--o{ Pets : "sahip (Restrict)"
    AspNetUsers ||--o| Veterinarians : "hesap (Restrict)"
    Clinics ||--o{ ClinicWorkingHours : "çalışma saati (Cascade)"
    Veterinarians }o--o{ Specialties : "SpecialtyVeterinarian"
    Veterinarians ||--o{ VeterinarianServices : "verdiği hizmet (Cascade)"
    VeterinaryServices ||--o{ VeterinarianServices : "(Cascade)"
    Veterinarians ||--o{ VeterinarianAvailabilities : "müsaitlik (Cascade)"
    Pets ||--o{ Vaccinations : "aşı (Cascade)"
    Pets ||--o{ Appointments : "randevu (Restrict)"
    Veterinarians ||--o{ Appointments : "(Restrict)"
    VeterinaryServices ||--o{ Appointments : "(Restrict)"
    Appointments ||--o{ ExaminationNotes : "muayene notu (Restrict)"

    AspNetUsers {
        string Id PK
        string FirstName
        string LastName
        string Email
    }
    Clinics {
        int Id PK
        string Name
        string Address
        string Phone
    }
    ClinicWorkingHours {
        int Id PK
        int ClinicId FK
        int DayOfWeek
        time OpeningTime
        time ClosingTime
        bool IsClosed
    }
    VeterinaryServices {
        int Id PK
        string Name UK
        string Description
        int DurationMinutes
        decimal Price
    }
    Specialties {
        int Id PK
        string Name UK
    }
    Veterinarians {
        int Id PK
        string UserId FK
        string PhotoPath
    }
    VeterinarianServices {
        int VeterinarianId PK
        int VeterinaryServiceId PK
    }
    SpecialtyVeterinarian {
        int SpecialtiesId PK
        int VeterinariansId PK
    }
    VeterinarianAvailabilities {
        int Id PK
        int VeterinarianId FK
        int DayOfWeek
        time StartTime
        time EndTime
    }
    Pets {
        int Id PK
        string OwnerId FK
        string Name
        string Species
        string Breed
        date BirthDate
        decimal Weight
    }
    Vaccinations {
        int Id PK
        int PetId FK
        string VaccineName
        date AppliedDate
        date NextDoseDate
    }
    Appointments {
        int Id PK
        int PetId FK
        int VeterinarianId FK
        int VeterinaryServiceId FK
        datetime StartTime
        datetime EndTime
        int DurationMinutes
        decimal Price
        int Status
    }
    ExaminationNotes {
        int Id PK
        int AppointmentId FK
        string Note
        datetime CreatedAt
    }
```

`VeterinarianServices` ve `SpecialtyVeterinarian` tabloları diyagramda ilişkilerin yanında ayrıca gösterilmiştir; ilk tabloda iki alan birlikte birincil anahtardır ve aynı zamanda yabancı anahtardır.

## 8. Uygulama Modülleri

### 8.1 Admin paneli

`/Admin` sayfası özet göstergeleri sunar: üye, evcil hayvan, veteriner ve hizmet sayıları, bugünkü ve bekleyen randevular, ayın tamamlanan randevu geliri ve son randevular. Kenar çubuğundan diğer yönetim sayfalarına geçilir. Gelir hesabı yalnızca tamamlanan randevuların kayıtlı ücretini toplar.

### 8.2 Veteriner yönetimi (Admin)

Admin veteriner hesabı oluşturur (ad, soyad, e-posta, telefon, parola, uzmanlıklar, verdiği hizmetler, fotoğraf), düzenler ve siler. Her veteriner için haftalık müsaitlik blokları tanımlanır; bloklar klinik çalışma saatleri içinde olmalı ve birbiriyle çakışmamalıdır. Gelecekte randevusu olan bir veterinerin müsaitliği silinemez veya daraltılamaz. Fotoğraflar 2 MB sınırı, dosya türü ve içerik denetimiyle kabul edilir.

### 8.3 Klinik ve hizmet yönetimi (Admin)

Klinik adı, adresi, telefonu ve haftanın yedi günü için açılış/kapanış saatleri düzenlenir; kapalı gün işaretlenince saat alanları devre dışı kalır. Hizmetler (ad, açıklama, süre 5–480 dakika, ücret) ve uzmanlıklar arama ve sayfalama ile listelenir, eklenir, düzenlenir ve silinir. Hizmet ve uzmanlık adları benzersizdir (Türkçe karşılaştırmayla, büyük/küçük harf duyarsız).

### 8.4 Üye paneli ve evcil hayvan yönetimi

Üye `/Member` sayfasında kendi hayvanlarını listeler, ekler, düzenler ve siler. Hayvan için ad, tür, ırk, doğum tarihi (ileri tarih olamaz) ve kilo girilir. Randevusu bulunan hayvan silinemez. Hayvan ayrıntı sayfasında aşı takvimi ve tamamlanmış muayene geçmişi görülür.

### 8.5 Aşı ve muayene geçmişi

Aşı kayıtları (aşı adı, uygulama tarihi, sonraki doz tarihi) yalnızca Admin ve ilgili veteriner tarafından eklenir ve düzenlenir; üye kendi hayvanının kayıtlarını okur. Veteriner yalnızca onaylanmış veya tamamlanmış randevusu olan hastanın kayıtlarına erişir. Sonraki doz tarihi uygulama tarihinden sonra olmalıdır. Aşı takvimi "geçmiş" ve "yaklaşan" olarak ayrılır. Muayene notunu yalnızca randevunun kendi veterineri, tamamlanmış randevu için yazar; üye kendi hayvanının tamamlanmış ziyaretlerindeki notları geçmişte görür.

### 8.6 Randevu yönetimi

Üye (veya Admin) randevu formunda hayvan, hizmet ve veteriner seçer; tarih seçildiğinde uygun saatler REST API'den (`/api/appointments/times`) AJAX ile yüklenir. Randevu "Beklemede" başlar. Durum akışı:

- Beklemede → Onaylandı veya Reddedildi (Admin veya ilgili veteriner)
- Onaylandı → Tamamlandı (Admin veya ilgili veteriner, randevu bittikten sonra)
- Beklemede/Onaylandı → İptal Edildi (randevu sahibi veya Admin, randevu başlamadan önce)

Üye yalnızca beklemedeki ve gelecekteki randevusunu düzenleyebilir. Admin yalnızca geçmişte olmayan, onaylanmamış ve notu bulunmayan randevuları silebilir; geçmiş kayıtlar korunur.

### 8.7 Veteriner paneli

`/Veterinarian` sayfasında veteriner, seçtiği tarih aralığındaki (varsayılan: bugünden itibaren 14 gün) kendi randevularını görür; onaylar, reddeder, tamamlar, hasta ayrıntısına gider ve muayene notu ekler.

## 9. Randevu Çakışma Algoritması ve İş Kuralları

Kurallar `Servisler/RandevuServisi.cs` içindedir. Randevu kaydedilirken şu adımlar uygulanır:

1. **Model doğrulaması:** Zorunlu alanlar ve kimlik değerleri kontrol edilir.
2. **Kilit ve transaction:** Yazma işlemi tek seferde bir isteğe izin veren bir kilit (`SemaphoreSlim`) ve veritabanı transaction'ı içinde yapılır. Kontrol ile yazma arasında başka bir istek araya giremez; aynı anda gelen iki istek aynı saate randevu alamaz.
3. **Sahiplik:** Üye yalnızca kendi hayvanı için randevu alabilir; başkasının hayvanı reddedilir.
4. **Hizmet ve veteriner:** Hizmet ve veteriner var olmalı, veteriner o hizmeti vermelidir.
5. **Gün kuralları (`GunuYukleAsync`):** O gün için klinik çalışma saati, veterinerin müsait blokları ve veteriner **veya** hayvana ait diğer randevular (reddedilen ve iptal edilenler hariç) tek sorguyla yüklenir.
6. **Zaman kontrolü (`ZamaniKontrolEt`):** Sırasıyla şunlar denetlenir:
   - başlangıç geçmişte olamaz;
   - bitiş başlangıçtan sonra olmalı ve randevu aynı gün içinde bitmelidir;
   - klinik o gün açık olmalı ve randevu çalışma saatleri içinde kalmalıdır;
   - randevunun tamamı veterinerin tek bir müsait bloğuna sığmalıdır (aradan geçemez);
   - çakışma yoktur.
7. **Çakışma koşulu:** Yeni randevu `[Bn, Bt)` aralığı, mevcut randevu `[Mb, Mt)` aralığıyla şu durumda çakışır:

   ```text
   yeniBaşlangıç < mevcutBitiş  VE  yeniBitiş > mevcutBaşlangıç
   ```

   Koşul sınırları dışlayıcı olduğundan bir randevu biter bitmez bir sonrakini başlatmak serbesttir. Aynı veterinerin iki randevusu çakışamaz; aynı hayvanın da farklı veterinerlerle aynı anda iki randevusu olamaz.
8. **Süre ve ücret:** Süre ve ücret hizmetten alınır. Mevcut bir randevu aynı hizmetle güncellenirse eski süre ve ücret korunur; hizmet değişirse yeniden hesaplanır. Bitiş = başlangıç + süre.

**Uygun saatlerin üretimi (`MusaitSaatleriGetirAsync`):** Veterinerin her müsait bloğunda başlangıç saatleri 15 dakikalık adımlarla denenir. Her aday saat için yukarıdaki `ZamaniKontrolEt` aynen çalıştırılır ve uygun olanlar listelenir. Böylece liste ile gerçek kayıt kuralı aynıdır.

**Durum değişiklikleri** (`DurumuDegistirAsync`) da aynı kilit altında yapılır. Onaylarken hizmet, takvim ve çakışma yeniden denetlenir; onaylamak için randevunun başlamamış olması, tamamlamak için bitmiş olması gerekir. Eski bir bağlamdaki "bekleyen" kayıt başka bir isteğin onayını ezemez; karar her seferinde veritabanındaki güncel kayıtla verilir.

## 10. REST API Entegrasyonu

Randevu seçenekleri, aşı kayıtları ve yönetim istatistikleri için GET uçları JSON verisi döndürür. Hasre AI ayrıca sohbet, onay, iptal ve geçmişi temizleme işlemleri için POST uçlarını kullanır. Kimlik doğrulama, web arayüzündeki Identity oturum çerezidir. `/api` altında oturum yoksa yönlendirme yerine `401`, yetkisiz rolde `403` döner. Hata gövdeleri `ProblemDetails` biçimindedir. Randevu yazma işlemleri MVC formu veya MCP aracıyla yapılır; ikisi de aynı `RandevuServisi`'ni çağırır.

### 10.1 Uç noktalar

| Metot | Adres | Roller | Açıklama | Durum kodları |
|---|---|---|---|---|
| GET | `/api/appointments/veterinarians?serviceId=` | Admin, Üye | Hizmeti veren veterinerler | 200, 400, 401, 403, 404 |
| GET | `/api/appointments/times?serviceId=&veterinarianId=&petId=&date=&excludeId=` | Admin, Üye | Uygun randevu saatleri | 200, 400, 401, 403, 404 |
| GET | `/api/pets/{petId}/vaccinations?name=&from=&to=&upcomingOnly=` | Admin, Veteriner, Üye | Aşı kayıtları (yetki dahilinde) | 200, 400, 401, 403, 404 |
| GET | `/api/admin/service-stats?from=&to=` | Admin | Hizmet bazında randevu sayısı ve tamamlanan gelir | 200, 400, 401, 403 |
| GET | `/api/assistant` | Üye | Hasre AI sohbet geçmişi ve bekleyen öneri | 200, 401 |
| POST | `/api/assistant/chat`, `/confirm`, `/cancel`, `/clear` | Üye | Hasre AI işlemleri | 200, 204, 401, 409 |

Durum kodlarının anlamı: `400` geçersiz parametre veya geçmiş tarih; `401` oturum yok; `403` rol yetkisiz; `404` kayıt yok **veya kullanıcının erişemediği kayıt** (başkasının hayvanı hakkında bilgi sızmaması için aynı yanıt verilir); `409` Hasre AI'da önceki istek hâlâ işleniyor.

### 10.2 DTO kullanımı

Yanıtlar veritabanı varlıkları yerine `GorunumModelleri/ApiYanitlari.cs` içindeki yanıt modelleriyle döner: `VeterinerSecenekYaniti`, `MusaitSaatlerYaniti`, `AsiKaydiYaniti`, `HizmetIstatistikYaniti`. JSON alan adları `[JsonPropertyName]` ile İngilizce (camelCase) sabitlenmiştir; böylece kod adları Türkçe olsa da API sözleşmesi değişmez.

### 10.3 LINQ filtreleme

Aşı uç noktası, `AsiServisi.AraAsync` içinde sorguyu adım adım süzer: önce hayvan yetkisi (üye kendi hayvanını, veteriner yalnızca hastasını görür), sonra isteğe bağlı aşı adı, tarih aralığı ve "yalnızca yaklaşan" koşulları `Where` ile eklenir; sonuç uygulama tarihine göre yeniden eskiye sıralanır. İstatistik uç noktası hizmet başına randevu sayısını ve yalnızca tamamlanan randevuların kayıtlı ücret toplamını LINQ ile hesaplar; tarih aralığı bitiş günü dahil süzülür. Başlangıç tarihi bitişten sonra ise `400` döner.

### 10.4 Örnek istek ve yanıtlar

Aşağıdaki gövdeler, yanıt modellerinin alanlarına göre hazırlanmış şema örnekleridir; değerler örnektir.

```http
GET /api/appointments/veterinarians?serviceId=1
```

```json
[ { "id": 1, "name": "Örnek Veteriner" } ]
```

```http
GET /api/appointments/times?serviceId=1&veterinarianId=1&petId=1&date=2027-01-05
```

```json
{ "date": "2027-01-05", "serviceId": 1, "veterinarianId": 1, "times": ["09:00", "09:15", "09:30"] }
```

```http
GET /api/pets/1/vaccinations?name=Kuduz&from=2026-01-01&to=2026-12-31
```

```json
[ { "id": 1, "petId": 1, "vaccineName": "Kuduz", "appliedDate": "2026-12-01", "nextDoseDate": "2027-12-01" } ]
```

```http
GET /api/admin/service-stats?from=2026-01-01&to=2026-12-31
```

```json
{
  "from": "2026-01-01",
  "to": "2026-12-31",
  "totalAppointments": 4,
  "totalCompletedRevenue": 600,
  "services": [
    { "serviceId": 1, "serviceName": "Genel Muayene", "appointmentCount": 4, "completedCount": 1, "completedRevenue": 600 }
  ]
}
```

Hata örneği (`ProblemDetails`, geçmiş tarih ile saat isteği): durum kodu `400`, `detail` alanında kuralın mesajı bulunur.

## 11. MCP Entegrasyonu

### 11.1 Çalışma mantığı

MCP (Model Context Protocol), yapay zekâ istemcilerinin bir uygulamanın araçlarını standart biçimde keşfetmesini ve çağırmasını sağlar. Hasre Vet, `ModelContextProtocol.AspNetCore` paketiyle `/mcp` adresinde **durumsuz (stateless) Streamable HTTP** MCP sunucusu sunar. Araçlar `Mcp/HasreVetMcpAraclari.cs` sınıfındadır ve REST API ile MVC'nin kullandığı **aynı servis sınıflarını** çağırır; servisler kullanıcının ilgili kayda erişim hakkını denetler.

### 11.2 Kimlik doğrulama

1. İstemci `POST /mcp-auth/token` adresine `{ "email": "...", "password": "..." }` gönderir. Hesap kilitleme açıktır; iki adımlı doğrulaması etkin hesaplara yalnızca parolayla token verilmez.
2. Yanıtta `accessToken`, `tokenType` ve `expiresIn` (1800 saniye) bulunur.
3. Sonraki her `/mcp` isteğinde `Authorization: Bearer <token>` başlığı gönderilir. MCP uçları kimlik doğrulama için oturum çerezini kabul etmez.
4. Her istekte token, güncel kullanıcıyla karşılaştırılır: kullanıcı silinirse, parolası veya rolü değişirse eski token `401` döner.

Sahip bilgisi hiçbir araçta parametre değildir; kullanıcı her zaman token'daki kimlikten gelir.

### 11.3 Araçlar

| Araç | Parametreler | Görev |
|---|---|---|
| `hayvanlarimi_listele` | – | Oturumdaki üyenin evcil hayvanlarını (id, ad, tür) listeler. Yalnızca Üye. |
| `hizmetleri_listele` | – | Hizmetleri (id, ad, süre, ücret) listeler. |
| `veterinerleri_listele` | – | Veterinerleri; uzmanlık ve verdikleri hizmetlerle birlikte listeler. |
| `uygun_saatler` | `serviceId`, `veterinarianId`, `petId`, `date` (yyyy-MM-dd) | Seçilen gün için boş randevu saatlerini döndürür. |
| `asi_takvimi` | `petId` | Yetkili olunan hayvanın aşı geçmişini ve yaklaşan aşılarını döndürür. |
| `randevu_olustur` | `petId`, `serviceId`, `veterinarianId`, `date`, `time` (HH:mm) | Beklemede randevu oluşturur (veri yazar). |

Listeleme araçları sayesinde istemci, kimlikleri bilmeden hayvan, hizmet ve veteriner adlarından kimlikleri bulabilir. Kural ihlallerinde araç hata sonucu (`isError`) döner.

### 11.4 Örnek araç çağrıları

İstemci sırası: token alma → `initialize` → `notifications/initialized` → `tools/list` veya `tools/call`. Aşağıdakiler JSON-RPC gövde örnekleridir (gerçek çıktı değil, şema örneğidir):

```json
{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}
```

```json
{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"asi_takvimi","arguments":{"petId":1}}}
```

```json
{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"uygun_saatler","arguments":{"serviceId":1,"veterinarianId":1,"petId":1,"date":"2027-01-05"}}}
```

```json
{"jsonrpc":"2.0","id":5,"method":"tools/call","params":{"name":"randevu_olustur","arguments":{"petId":1,"serviceId":1,"veterinarianId":1,"date":"2027-01-05","time":"09:00"}}}
```

Araç sonuçlarının alan yapısı:

```json
{ "pets": [ { "id": 1, "name": "Pamuk", "species": "Kedi" } ] }
```

```json
{ "date": "2027-01-05", "serviceId": 1, "veterinarianId": 1, "petId": 1, "times": ["09:00", "09:15"] }
```

```json
{ "appointmentId": 12, "petId": 1, "status": "Pending", "start": "2027-01-05 09:00" }
```

Komut satırından denemek için `Scripts/Invoke-HasreVetMcp.ps1` kullanılır:

```powershell
$credential = Get-Credential -Message 'Hasre Vet hesabı'
.\Scripts\Invoke-HasreVetMcp.ps1 -BaseUrl 'https://localhost:7145' -Credential $credential
.\Scripts\Invoke-HasreVetMcp.ps1 -BaseUrl 'https://localhost:7145' -Credential $credential `
    -Tool asi_takvimi -ArgumentsJson '{"petId":1}'
```

`.mcp.json` dosyası sunucuyu Claude Code için `hasrevet` adıyla tanımlar; token dosyaya yazılmaz, `HASREVET_MCP_TOKEN` ortam değişkeninden okunur (bkz. [16.7](#167-mcp-bağlantısı)).

### 11.5 Ortak servis katmanı

MVC, REST ve MCP aynı `RandevuServisi`, `AsiServisi`, `EvcilHayvanServisi` ve `KlinikServisi` sınıflarını kullanır. Örneğin web formundan, MCP'den ve Hasre AI'dan gelen randevu istekleri aynı `KaydetAsync` metodundan geçer; çakışma ve yetki kuralı bir kez yazılmıştır.

## 12. Hasre AI Yapay Zekâ Asistanı

Hasre AI, üyelere özel, sayfanın sağ altındaki sohbet penceresidir (`Views/Shared/_AsistanKutusu.cshtml`, `wwwroot/js/asistan.js`). Hayvanları, hizmetleri, veterinerleri, aşı takvimini ve uygun saatleri sorar; randevu hazırlayıp kullanıcı onayıyla kaydeder.

### 12.1 Ollama ve Qwen3 4B Instruct

Uygulama sunucusu, yerel **Ollama** hizmetindeki `qwen3:4b-instruct` modelini kullanır. Ayarlar `appsettings.json` içindeki `Assistant` bölümündedir:

| Ayar | Varsayılan |
|---|---|
| `OllamaUrl` | `http://localhost:11434/api/chat` |
| `Model` | `qwen3:4b-instruct` |
| `Temperature` | `0.2` |
| Bağlam uzunluğu / zaman aşımı | 8192 / 120 saniye |

Model yalnızca "hangi aracın çalışacağına" karar verir; en fazla 400 token üretir ve araç döngüsü yoktur (her mesajda model en çok bir kez çağrılır).

### 12.2 Hibrit mesaj işleme

Küçük bir model yanılabileceği için mesajlar önce kurallarla işlenir (`AsistanServisi.YanitlaAsync`):

1. **Hızlı işlem düğmeleri** (Hayvanlarım, Aşı takvimim, Randevu al, Müsait saatler, Hizmetler ve ücretler) modele hiç gitmez; doğrudan MCP aracı çalıştırılır.
2. **Tıbbi sorular** (teşhis, ilaç vb.) kalıp eşleşmesiyle yakalanır ve model çağrılmadan reddedilir; kullanıcı veterinere yönlendirilir.
3. **Mevcut randevu soruları** panel sayfasına yönlendirilir.
4. **Niyet tespiti:** Düzenli ifadelerle randevu, saat, aşı, ücret, veteriner ve hayvan niyetleri belirlenir. Ücret, veteriner ve hayvan listeleri gibi basit okumalar doğrudan MCP aracıyla yanıtlanır.
5. **Randevu taslağı:** Tarih ve saat ifadeleri (`yarın`, `salı`, `14:30` vb.) `TurkceTarihler` sınıfıyla çözülür; eksik bilgi sorulur ve konuşma boyunca taslakta tutulur.
6. Diğer durumlarda niyete uygun yalnızca ilgili araç tanımı modele verilir ve modelin seçtiği araç çalıştırılır.
7. Model araç kullanmadan ücret, saat veya işlem sonucu söylerse (uydurma) yanıt gösterilmez, "yalnızca klinik kayıtlarından bilgi verebilirim" mesajı döner.

Modele yalnızca sistem talimatı, kısa konuşma geçmişi (en çok 8 mesaj) ve araç tanımları gönderilir; kullanıcı kimliği, token veya parola gönderilmez. Araçlar modele kimlik yerine isimle (hayvan adı, hizmet adı) tanıtılır; kimlikleri sunucu MCP listeleme araçlarından çözer.

### 12.3 MCP istemci bağlantısı

Asistan, uygulamanın kendi `/mcp` ucuna gerçek bir MCP istemcisiyle (`McpAracIstemcisi`) bağlanır. Oturumdaki üye adına sunucuda 5 dakikalık bir Bearer token üretilir; bu token ne modele ne de tarayıcıya verilir. Böylece asistan, kullanıcının sahip olmadığı bir veriye erişemez; yetki kontrolleri servis katmanında yapılır.

### 12.4 Kullanıcı onaylı randevu oluşturma

Randevu isteğinde asistan hemen kayıt yapmaz. Araç sonuçlarından hayvan, hizmet, veteriner, tarih, saat, süre ve ücret içeren bir **onay kartı** üretilir. Kart yalnızca tek kullanımlık bir öneri kimliği taşır (gerçek kimlikler tarayıcıya gönderilmez) ve 5 dakika geçerlidir. Kullanıcı "Randevuyu onayla" düğmesine bastığında `POST /api/assistant/confirm` çağrılır ve randevu `randevu_olustur` aracıyla, yani normal çakışma ve yetki kurallarıyla kaydedilir. Süresi dolmuş veya kullanılmış öneri reddedilir. "Vazgeç" önerinin silinmesini sağlar.

### 12.5 Güvenlik ve sınırlamalar

- Yalnızca Üye rolü kullanabilir; POST isteklerinde antiforgery belirteci zorunludur.
- Aynı kullanıcının eşzamanlı iki isteği engellenir (`409`).
- Sohbet oturumu bellekte tutulur, 30 dakika kullanılmazsa silinir; sunucu yeniden başlayınca kaybolur.
- Mesajlar tarayıcıda metin olarak eklenir; HTML çalıştırılmaz.
- Asistan tıbbi tavsiye vermez, yalnızca klinik kayıtlarındaki bilgiyi aktarır.
- Küçük bir yerel model olduğu için anlamadığı ifadelerde yanıt veremeyebilir; Ollama kapalıysa kullanıcıya bilgi mesajı gösterilir ve hızlı işlem düğmeleri çalışmaya devam eder.
- Yanıt süresi bilgisayarın donanımına bağlıdır.

## 13. Güvenlik ve Veri Doğrulama

**Kimlik ve oturum:** Parolalar Identity tarafından tuzlanmış özetle saklanır. Kayıtta parola en az 6 karakter olmalı ve büyük harf, küçük harf, rakam ve özel karakter içermelidir. Başarısız girişler hesabı geçici olarak kilitler. Kullanıcının silinmesi veya parola değişikliği, oturum çerezini en geç bir dakika içinde geçersiz kılar. Hesap silme için parola yeniden istenir.

**Yetkilendirme:** `[Authorize]` ile rol denetimi ve servis katmanında sahiplik denetimi birlikte uygulanır (bkz. Bölüm 6). Yetkisiz erişimde API `401/403`, web arayüzü giriş veya erişim reddedildi sayfasına yönlendirir.

**CSRF:** Tüm POST istekleri genel `AutoValidateAntiforgeryToken` filtresiyle korunur; fetch isteklerinde belirteç başlıkla gönderilir.

**Doğrulama:** Her form hem istemcide (jQuery Validation, `wwwroot/js/dogrulama.js`) hem sunucuda doğrulanır. Sunucuda `DataAnnotations`, özel öznitelikler (`GecmisOlmayanTarihAttribute`, `GelecekOlmayanTarihAttribute`, `TarihSonrasiAttribute`) ve `IValidatableObject` kuralları kullanılır. Servisler, MVC dışından (API, MCP) gelen modelleri de `ModelDogrulama` ile aynı kurallardan geçirir. Hata mesajları Türkçedir. Başlıca kurallar: hizmet süresi 5–480 dakika, ücret negatif olamaz, hayvan kilosu 0,01–1000, doğum tarihi ileri tarih olamaz, aşı sonraki doz tarihi uygulama tarihinden sonra olmalı, kapanış saati açılıştan sonra olmalı, telefon biçimi geçerli olmalı.

**Fotoğraf yükleme:** Yalnızca JPEG, PNG ve WEBP; en çok 2 MB; 100–4000 piksel. Dosya adı kullanıcıdan alınmaz, içerik başlığı ve görüntü verisi doğrulanır, dosyalar `wwwroot/uploads/vets/` içine rastgele adla kaydedilir ve `X-Content-Type-Options: nosniff` ile sunulur.

**Veri erişimi:** Tüm sorgular EF Core/LINQ ile parametreli çalışır; ham SQL kullanılmaz. Başkasının kaydı için "bulunamadı" yanıtı verilerek bilgi sızması önlenir.

**Gizli bilgiler:** Admin parolası depoda tutulmaz; `dotnet user-secrets` ile yerel olarak verilir. `.gitignore` veritabanı dosyalarını (`*.db`), `secrets.json`, `.env` ve yerel yapılandırma dosyalarını dışarıda bırakır. MCP token'ı yalnızca ortam değişkeninde bulunur. Üretim ortamında HTTPS yönlendirmesi ve HSTS açıktır.

## 14. Uygulama Ekran Görüntüleri

Görüntüler uygulamanın uçtan uca testleri çalıştırılırken tarayıcıdan alınmıştır ve `docs/screenshots/` klasöründedir.

### 14.1 Ana sayfa
![Ana sayfa](docs/screenshots/ana-sayfa.png)

Herkese açık ana sayfa: klinik tanıtımı, hizmetler, hekimler ve iletişim bölümleri. Mobil görünüm:

![Ana sayfa mobil](docs/screenshots/ana-sayfa-mobil.png)

### 14.2 Giriş ve kayıt
![Giriş](docs/screenshots/giris.png)
![Kayıt](docs/screenshots/kayit.png)

Giriş ve üye kayıt formları; alan hataları istemci ve sunucu doğrulamasıyla Türkçe gösterilir.

### 14.3 Admin paneli
![Admin paneli](docs/screenshots/admin-paneli.png)

Özet göstergeler ve son randevular.

### 14.4 Klinik ve hizmet yönetimi
![Klinik ayarları](docs/screenshots/admin-klinik-ayarlari.png)
![Hizmetler](docs/screenshots/admin-hizmetler.png)

### 14.5 Veteriner yönetimi
![Veteriner listesi](docs/screenshots/admin-veterinerler.png)
![Veteriner ekleme](docs/screenshots/admin-veteriner-ekle.png)
![Veteriner müsaitliği](docs/screenshots/admin-veteriner-musaitlik.png)

### 14.6 Üye paneli ve evcil hayvan yönetimi
![Üye paneli](docs/screenshots/uye-paneli-hayvanlarim.png)
![Evcil hayvan ekleme](docs/screenshots/evcil-hayvan-ekle.png)

### 14.7 Aşı ve muayene geçmişi
![Üye hayvan ayrıntısı ve aşı geçmişi](docs/screenshots/uye-hayvan-detay-asi-gecmisi.png)
![Yönetici hasta ayrıntısı](docs/screenshots/asi-ve-muayene-gecmisi-yonetici.png)

### 14.8 Randevu oluşturma
![Randevu formu](docs/screenshots/randevu-olustur.png)
![Çakışma uyarısı](docs/screenshots/randevu-cakisma-uyarisi.png)
![Randevu ayrıntısı](docs/screenshots/randevu-detay.png)

### 14.9 Veteriner paneli
![Veteriner paneli](docs/screenshots/veteriner-paneli.png)
![Veteriner takvimi](docs/screenshots/veteriner-takvimi.png)
![Veteriner hasta ayrıntısı](docs/screenshots/veteriner-hasta-detayi.png)

### 14.10 Hasre AI sohbeti
![Hasre AI sohbeti](docs/screenshots/hasre-ai-sohbet.png)
![Hasre AI onay kartı](docs/screenshots/hasre-ai-onay-karti.png)
![Hasre AI mobil](docs/screenshots/hasre-ai-mobil.png)

### 14.11 MCP istemcisinden gerçek araç çağrıları

Aşağıdaki görüntüler, izole bir test ortamında (geçici SQLite veritabanı, ayrı sunucu süreci; geliştirme veritabanına dokunulmadan) gerçek uygulama, gerçek MCP sunucusu ve yerel Ollama (`qwen3:4b-instruct`) ile Playwright üzerinden alınmıştır. Test ortamında bir üye hesabı ve "Pamuk" adlı bir kedi oluşturulmuş, Pamuk için Admin tarafından "Kuduz Aşısı" kaydı girilmiştir. Hesap bilgileri ve token'lar görüntülerde yer almaz.

**Hasre AI üzerinden (asistan, MCP istemcisi olarak uygulamanın `/mcp` ucuna bağlanır):**

1. Evcil hayvanları listeleme → `hayvanlarimi_listele`

   ![Hayvanları listeleme](docs/screenshots/mcp-hasre-ai-hayvanlar.png)

2. Pamuk'un aşı geçmişi → `asi_takvimi`

   ![Aşı geçmişi](docs/screenshots/mcp-hasre-ai-asi-gecmisi.png)

3. Uygun randevu saatleri → `uygun_saatler` (hizmet ve veteriner kimlikleri `hizmetleri_listele` ve `veterinerleri_listele` ile çözülür)

   ![Uygun saatler](docs/screenshots/mcp-hasre-ai-uygun-saatler.png)

4. Randevu isteği; kayıt yapılmadan önce onay kartı gösterilir

   ![Onay kartı](docs/screenshots/mcp-hasre-ai-onay-karti.png)

5. Kullanıcı onaylayınca randevu `randevu_olustur` aracıyla oluşturulur

   ![Randevu oluşturuldu](docs/screenshots/mcp-hasre-ai-randevu-olusturuldu.png)

   ![Randevu listesi](docs/screenshots/mcp-randevu-listesi.png)
**Teknik görsellerin kaynağı**

Aşağıdaki iki görsel, gerçek sunucu ve istemci çıktılarının HTML ile biçimlendirilmesiyle oluşturuldu. Üstteki sohbet ve randevu ekranları ise Playwright ile doğrudan uygulamadan alındı.


**Sunucu tarafı:** Uygulamanın günlüğünde (MCP kategorisi ayrıntılı günlük düzeyinde) her `tools/call` isteğinin araç adı ve sonucu (`IsError = False`) görülür. Hasre AI'nın tek bir mesaj için birden fazla listeleme aracını çağırdığı da bu kayıtta izlenebilir.

![Sunucu günlüğü](docs/screenshots/mcp-sunucu-arac-cagrilari.png)

**Komut satırı istemcisi (`Scripts/Invoke-HasreVetMcp.ps1`):** Betik token alır, `initialize` yapar ve `tools/list` veya `tools/call` gönderir. Görüntüde önce `tools/list` ile altı aracın adı ve parametreleri, ardından araç çağrılarının gerçek istek parametreleri ve sonuçları vardır. Betik yalnızca HTTPS adreslerini kabul ettiği için yerel HTTP test sunucusunda, yalnızca HTTPS denetimi satırı çıkarılmış geçici bir kopyası çalıştırılmıştır; başka bir değişiklik yoktur. Çağrıların sonucu, istemciye dönen veriler ve sunucu günlüğü birlikte incelenerek doğrulandı.

![MCP betiği çıktısı](docs/screenshots/mcp-betik-cagrilari.png)

## 15. Testler ve Doğrulama

Testler `Tests/` klasöründedir ve ana projeden ayrı derlenir.

| Test türü | Proje | Kapsam |
|---|---|---|
| Birim ve entegrasyon | `Tests/HasreVet.Tests` (xUnit) | Randevu kuralları, yetkilendirme, doğrulama, fotoğraf denetimi, REST API hattı (HTTP, filtreler, antiforgery), MCP (token, araçlar, sahiplik), Hasre AI (sahte Ollama ile), migration ve seed tekrarlanabilirliği |
| Uçtan uca | `Tests/HasreVet.E2E` (Playwright) | Gerçek tarayıcıda giriş/kayıt, rol panelleri, hayvan ve randevu akışı, yönetim ekranları, yetkisiz erişim, duyarlı tasarım |
| Yardımcı denetimler | `Tests/*.ps1`, `NoteClientValidationChecks.js` | Statik bağlantı denetimi, MCP istemci simülasyonu, istemci doğrulama kuralı |

Testlerde SQLite geçici dosya veya bellek veritabanı kullanılır; geliştirme veritabanına dokunulmaz. Hasre AI birim testlerinde Ollama yanıtlarını bir HTTP test bileşeni üretir. Tarayıcı testi, Ollama erişilemezken serbest sohbette uyarı gösterildiğini ve açık bir randevu isteğinin MCP üzerinden onayla kaydedildiğini denetler.

**18 Aralık 2026 tarihli test ve derleme kayıtları**

| Kontrol | Sonuç |
|---|---|
| `dotnet test Tests/HasreVet.Tests` | 182 test, 182 başarılı, 0 başarısız |
| `dotnet test Tests/HasreVet.E2E` | Chromium ile 16 test, 16 başarılı, 0 başarısız |
| `node Tests/NoteClientValidationChecks.js` | 6 istemci doğrulama kontrolü başarılı |
| Veritabanı şeması | Kod adları Türkçeleştirildikten sonra migration SQL'i ve modelden üretilen şema önceki sürümle birebir aynıdır; bekleyen model değişikliği yoktur |
| `dotnet build` (ana proje, test projeleri) | 0 uyarı, 0 hata |

Ollama açıkken ayrı bir gösterimde Pamuk’un aşı kaydı sorgulandı ve onaylanan randevu talebi listeye eklendi (Bölüm 14.11). Bu gösterim tablodaki E2E sonucundan ayrı değerlendirildi. Mobil cihazda gerçek donanım denemesi ve süreçler arası (birden çok sunucu) randevu yarışı denenmemiştir; çakışma koruması tek sunucu sürecindeki kilit ve transaction ile sağlanır.

## 16. Kurulum ve Çalıştırma

### 16.1 Gereksinimler

- [.NET 10 SDK](https://dotnet.microsoft.com/download) (`dotnet --version` 10.x göstermeli)
- (İsteğe bağlı) Hasre AI için [Ollama](https://ollama.com)
- (İsteğe bağlı) E2E testleri için Playwright tarayıcısı

### 16.2 NuGet bağımlılıkları

`dotnet restore` ile otomatik indirilir. Başlıca paketler: `Microsoft.EntityFrameworkCore.Sqlite`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Design/Tools` (10.0.16) ve `ModelContextProtocol.AspNetCore` (1.0.0). EF aracı (`dotnet-ef`) `dotnet-tools.json` ile tanımlıdır.

### 16.3 SQLite ve migration

Bağlantı cümlesi `appsettings.json` içinde `DataSource=app.db;Cache=Shared` olarak tanımlıdır. Uygulama açılırken `MigrateAsync` çalışır ve veritabanı yoksa oluşturur. Elle uygulamak için:

```powershell
dotnet tool restore
dotnet ef database update
```

### 16.4 Identity ve admin hesabı

Admin e-postası `<Seed:StudentNumber>@sakarya.edu.tr` biçimindedir (`appsettings.json` içinde `Seed:StudentNumber` = `b241210552`). Parola depoya yazılmaz; user-secrets ile verilir:

```powershell
dotnet user-secrets set "Seed:AdminPassword" "<admin-parolası>"
```

Parola tanımlı değilse admin hesabı oluşturulmaz ve günlükte uyarı yazılır. Development ortamında `Data/DemoVeri.cs` örnek klinik, hizmet ve veteriner kayıtlarını ekler; örnek veterinerlerin parolası yoktur, sunumda Admin panelinden giriş yapabilen bir veteriner hesabı oluşturulmalıdır. Üye hesabı kayıt ekranından açılır.

İlk çalıştırmada yönetici parolasını önceden tanımlayın. Aynı e-posta ile bir üye zaten kayıtlıysa uygulama bu hesaba kendiliğinden yönetici rolü vermez. Randevu alınabilmesi için yönetici panelinde **Veterinerler** bölümünden bir hekime hizmet atayın ve müsait olduğu gün ve saatleri girin.

### 16.5 User-secrets yapılandırması

`HasreVet.csproj` içinde `UserSecretsId` tanımlıdır. Gizli değerler `secrets.json` dosyasında kullanıcı profilinde saklanır, proje klasörüne yazılmaz.

### 16.6 Ollama kurulumu ve model indirme

```powershell
ollama pull qwen3:4b-instruct
ollama serve        # Yalnızca Ollama çalışmıyorsa ayrı terminalde başlatın.
```

Farklı bir adres veya model kullanılacaksa `appsettings.json` içindeki `Assistant` bölümü (veya user-secrets) değiştirilir. Ollama çalışmıyorsa uygulamanın geri kalanı etkilenmez.

### 16.7 MCP bağlantısı

Bu bölüm isteğe bağlı Claude Code bağlantısını açıklar. Site içindeki Hasre AI kendi MCP istemcisini kullanır. Yerel örnekte `.mcp.json` dosyasında `mcpServers.hasrevet.url` değerini `http://localhost:5270/mcp` olarak ayarlayın. Farklı bir port seçerseniz uygulama adresi, token isteği ve MCP adresinde aynı portu kullanın.

```powershell
dotnet run --launch-profile http -- --urls http://localhost:5270
```

İkinci terminalde token alıp ortam değişkenine yazın ve Claude Code'u aynı terminalden açın:

```powershell
$c = Get-Credential -Message 'Hasre Vet üye hesabı'
$body = @{ email = $c.UserName; password = $c.GetNetworkCredential().Password } | ConvertTo-Json
$env:HASREVET_MCP_TOKEN = (Invoke-RestMethod http://localhost:5270/mcp-auth/token -Method Post `
    -ContentType 'application/json; charset=utf-8' -Body ([Text.Encoding]::UTF8.GetBytes($body))).accessToken
Remove-Variable c, body
claude
```

Token 30 dakika geçerlidir. Parola ve token hiçbir dosyaya veya depoya yazılmamalıdır.

### 16.8 Projeyi sıfırdan çalıştırma

```powershell
git clone https://github.com/RoyalElfen/Vet_Clinic_System.git
Set-Location -LiteralPath "./Vet_Clinic_System/b241210552 Hasre-Vet"
dotnet tool restore
dotnet restore
dotnet user-secrets set "Seed:AdminPassword" "<admin-parolası>"
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --launch-profile https
```

Adresler: `https://localhost:7145` ve `http://localhost:5161` (`Properties/launchSettings.json`). HTTPS geliştirme sertifikası güvenilir değilse `dotnet dev-certs https --trust` çalıştırılır.

Testler için:

```powershell
dotnet test Tests/HasreVet.Tests
# E2E: tarayıcıyı bir kez kurun, sonra çalıştırın
dotnet build Tests/HasreVet.E2E
pwsh Tests/HasreVet.E2E/bin/Debug/net10.0/playwright.ps1 install chromium
dotnet test Tests/HasreVet.E2E
```

## 17. Sonuç ve Değerlendirme

Hasre Vet ile tek klinikli bir randevu ve hasta takip sistemi; MVC, EF Core, Identity, REST API, MCP ve yerel yapay zekâ asistanı bir arada olacak şekilde geliştirilmiştir. Ortak servis katmanı sayesinde yetki, doğrulama ve çakışma kuralları web, API, MCP ve asistan için tek yerde tutulmuş, bu da kuralların her arayüzde aynı çalışmasını sağlamıştır. Randevu çakışması kilit, transaction ve aralık karşılaştırmasıyla önlenmiş; Hasre AI'da modelin kararları kurallarla sınırlanıp kayıt işlemi kullanıcı onayına bağlanmıştır.

**Sınırlamalar:** Tek klinik tasarlanmıştır; bildirim (e-posta/SMS) ve ödeme yoktur. Randevu çakışma koruması tek sunucu sürecine göre tasarlanmıştır. Hasre AI küçük bir yerel model kullandığı için kapsamı kurallarla dar tutulmuştur ve yanıt süresi donanıma bağlıdır. MCP bağlantısı OAuth keşfi ve yenileme token'ı sunmaz. Randevu oluşturmak için bağımsız bir REST ucu bulunmaz. Üye, web formu veya MCP kullanan asistan üzerinden randevu talebi oluşturabilir.

**Geliştirme önerileri:** Bildirim sistemi, çok şubeli yapı, randevu yazma için REST uçları, kalıcı sohbet geçmişi ve ek dil modeli seçenekleri.

## 18. Kaynakça ve Görsel Kaynakları

**Teknik kaynaklar**

- Microsoft. ASP.NET Core MVC belgeleri. https://learn.microsoft.com/aspnet/core/mvc
- Microsoft. Entity Framework Core belgeleri (Code First, Migrations). https://learn.microsoft.com/ef/core
- Microsoft. ASP.NET Core Identity belgeleri. https://learn.microsoft.com/aspnet/core/security/authentication/identity
- Model Context Protocol belirtimi. https://modelcontextprotocol.io
- MCP C# SDK (ModelContextProtocol.AspNetCore). https://github.com/modelcontextprotocol/csharp-sdk
- Ollama belgeleri. https://ollama.com
- Qwen3 model ailesi (Ollama model kütüphanesi). https://ollama.com/library/qwen3
- Bootstrap 5 ve Bootstrap Icons. https://getbootstrap.com
- jQuery, jQuery Validation ve jQuery Unobtrusive Validation. https://jquery.com
- SQLite. https://www.sqlite.org
- Playwright for .NET. https://playwright.dev/dotnet
- Yazı tipleri: Playfair Display ve Manrope (Fontsource, SIL OFL). Yazı tipleri ve Bootstrap Icons 1.11.3 (MIT) yerel olarak sunulur. Lisansları `wwwroot/lib/` altındaki ilgili klasörlerde yer alır.

**Görsel kaynakları**

`wwwroot/img/` altındaki görseller: `hero.jpg`, `about.jpg`, `auth-pets.jpg`, `vets/vet-1.jpg`, `vets/vet-2.jpg`, `vets/vet-3.jpg` ve `logo.svg`.

Fotoğrafların özgün bağlantıları ve logonun kaynak kaydı proje dosyalarında bulunmadığından bu görsellerin lisansları doğrulanamadı.
