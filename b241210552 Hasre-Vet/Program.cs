using HasreVet.Controllers;
using HasreVet.Data;
using HasreVet.Mcp;
using HasreVet.Modeller;
using HasreVet.Servisler;
using HasreVet.Servisler.Asistan;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

var olusturucu = WebApplication.CreateBuilder(args);

var baglantiCumlesi = olusturucu.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
olusturucu.Services.AddDbContext<ApplicationDbContext>(secenekler => secenekler.UseSqlite(baglantiCumlesi));
olusturucu.Services.AddDatabaseDeveloperPageExceptionFilter();

olusturucu.Services.AddIdentity<ApplicationUser, IdentityRole>(secenekler =>
    {
        secenekler.User.RequireUniqueEmail = true;
        secenekler.Stores.MaxLengthForKeys = 128; // Mevcut migration ile aynı anahtar uzunluğu
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<TurkceKimlikHataAciklayicisi>()
    .AddDefaultTokenProviders();

olusturucu.Services.ConfigureApplicationCookie(secenekler =>
{
    secenekler.LoginPath = "/Account/Login";
    secenekler.AccessDeniedPath = "/Account/AccessDenied";

    // API istekleri yönlendirme yerine 401/403 alır.
    secenekler.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    secenekler.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api")) context.Response.StatusCode = StatusCodes.Status403Forbidden;
        else context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

// MCP istemcileri cookie yerine kısa ömürlü Bearer token kullanır (/mcp-auth/token).
olusturucu.Services.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme,
    secenekler => secenekler.BearerTokenExpiration = TimeSpan.FromMinutes(30));

// Stateless: her MCP isteği kendi Bearer kimliğiyle çalışır; oturum kimliği paylaşılmaz.
olusturucu.Services.AddMcpServer()
    .WithHttpTransport(secenekler => secenekler.Stateless = true)
    .WithTools<HasreVetMcpAraclari>();

olusturucu.Services.AddHttpContextAccessor();
olusturucu.Services.AddScoped<YetkiBilgisi>();
olusturucu.Services.AddScoped<HesapServisi>();
olusturucu.Services.AddScoped<KlinikServisi>();
olusturucu.Services.AddScoped<YonetimPaneliServisi>();
olusturucu.Services.AddScoped<HizmetKatalogServisi>();
olusturucu.Services.AddScoped<UzmanlikServisi>();
olusturucu.Services.AddScoped<EvcilHayvanServisi>();
olusturucu.Services.AddScoped<AsiServisi>();
olusturucu.Services.AddScoped<RandevuServisi>();
olusturucu.Services.AddScoped<FotografDeposu>();
olusturucu.Services.AddScoped<VeterinerYonetimServisi>();

// Hasre AI: Ollama sunucu tarafından çağrılır; araçlar uygulamanın kendi MCP ucundan kullanılır.
olusturucu.Services.Configure<AsistanAyarlari>(olusturucu.Configuration.GetSection("Assistant"));
olusturucu.Services.AddSingleton(TimeProvider.System);
olusturucu.Services.AddSingleton<AsistanOturumlari>();
olusturucu.Services.AddHttpClient<OllamaIstemcisi>((hizmetler, httpIstemcisi) =>
    httpIstemcisi.Timeout = TimeSpan.FromSeconds(hizmetler.GetRequiredService<IOptions<AsistanAyarlari>>().Value.ZamanAsimiSaniye));
olusturucu.Services.AddHttpClient(McpAracIstemcisi.HttpIstemciAdi)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
olusturucu.Services.AddScoped<McpAracIstemcisi>();
olusturucu.Services.AddScoped<AsistanServisi>();

// Silinen veya şifresi değişen kullanıcının oturumu en geç 1 dakikada sonlanır.
olusturucu.Services.Configure<SecurityStampValidatorOptions>(secenekler => secenekler.ValidationInterval = TimeSpan.FromMinutes(1));
olusturucu.Services.AddControllersWithViews(secenekler =>
{
    secenekler.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    secenekler.Conventions.Add(new AdresAdiKurali());

    var mesajlar = secenekler.ModelBindingMessageProvider;
    mesajlar.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    mesajlar.SetValueMustBeANumberAccessor(_ => "Lütfen bir sayı giriniz.");
    mesajlar.SetAttemptedValueIsInvalidAccessor((_, _) => "Girilen değer geçersiz.");
    mesajlar.SetValueIsInvalidAccessor(_ => "Girilen değer geçersiz.");
});

var uygulama = olusturucu.Build();

using (var kapsam = uygulama.Services.CreateScope())
{
    await kapsam.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
    await BaslangicVerisi.BaslatAsync(kapsam.ServiceProvider, uygulama.Configuration, uygulama.Environment.IsDevelopment());

    if (uygulama.Environment.IsDevelopment())
    {
        await DemoVeri.BaslatAsync(kapsam.ServiceProvider);
    }
}

if (uygulama.Environment.IsDevelopment())
{
    uygulama.UseMigrationsEndPoint();
}
else
{
    uygulama.UseExceptionHandler("/Home/Error");
    uygulama.UseHsts();
}

uygulama.UseHttpsRedirection();
// Bulunamayan sayfa/kayıt boş ekran yerine açıklama gösterir; API ve MCP yanıtları değişmez.
uygulama.UseWhen(httpBaglami => !httpBaglami.Request.Path.StartsWithSegments("/api") && !httpBaglami.Request.Path.StartsWithSegments("/mcp"),
    dal => dal.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}"));
uygulama.UseRequestLocalization("tr-TR");
// Sonradan yüklenen fotoğraflar MapStaticAssets kapsamında olmadığı için gereklidir.
uygulama.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.XContentTypeOptions = "nosniff"
});
uygulama.UseRouting();

uygulama.UseAuthentication();
uygulama.UseAuthorization();

uygulama.MapStaticAssets();

uygulama.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

uygulama.HasreVetMcpUcNoktasiniEsle();

uygulama.Run();


