// Hasre AI sohbet penceresi. Mesajlar her zaman metin olarak eklenir (HTML çalıştırılmaz).
(() => {
    const kok = document.getElementById('hasreAi');
    if (!kok) return;
    const idIleBul = id => document.getElementById(id);
    const pencere = idIleBul('aiWindow'), acmaDugmesi = idIleBul('aiToggle'), mesajListesi = idIleBul('aiMessages'), girdi = idIleBul('aiInput');
    const karsilama = mesajListesi.firstElementChild;
    let mesgul = false, yuklendi = false;

    function mesajEkle(metin, rol) {
        const oge = document.createElement('div');
        oge.className = 'ai-message ai-' + rol;
        oge.textContent = metin;
        mesajListesi.appendChild(oge);
        asagiKaydir();
        return oge;
    }

    function asagiKaydir() { mesajListesi.scrollTop = mesajListesi.scrollHeight; }

    function kartlariKaldir() { mesajListesi.querySelectorAll('.ai-card').forEach(kart => kart.remove()); }

    // Sunucudan gelen randevu önerisini onay kartı olarak gösterir (JSON alan adları sunucuyla aynıdır).
    function kartCiz(oneri) {
        kartlariKaldir();
        const kutu = document.createElement('div');
        kutu.className = 'ai-card';
        const ayrintilar = document.createElement('dl');
        [['Hayvan', oneri.pet], ['Hizmet', oneri.service], ['Veteriner', oneri.veterinarian], ['Tarih', oneri.date],
            ['Saat', oneri.time], ['Süre', oneri.durationMinutes + ' dk'], ['Ücret', oneri.price]].forEach(([baslik, deger]) => {
            const terim = document.createElement('dt'), veri = document.createElement('dd');
            terim.textContent = baslik;
            veri.textContent = deger;
            ayrintilar.append(terim, veri);
        });
        const onayDugmesi = document.createElement('button'), iptalDugmesi = document.createElement('button');
        onayDugmesi.type = iptalDugmesi.type = 'button';
        onayDugmesi.className = 'btn btn-primary btn-sm me-2';
        onayDugmesi.textContent = 'Randevuyu onayla';
        iptalDugmesi.className = 'btn btn-outline-primary btn-sm';
        iptalDugmesi.textContent = 'Vazgeç';
        onayDugmesi.addEventListener('click', () => gonder('/confirm', { proposalId: oneri.proposalId }));
        iptalDugmesi.addEventListener('click', () => gonder('/cancel', {}));
        kutu.append(ayrintilar, onayDugmesi, iptalDugmesi);
        mesajListesi.appendChild(kutu);
        asagiKaydir();
    }

    function mesgulAyarla(deger) {
        mesgul = deger;
        kok.querySelectorAll('.ai-quick button, .ai-form button, .ai-card button, #aiClear').forEach(dugme => dugme.disabled = deger);
    }

    async function istekGonder(yol, govde) {
        const yanit = await fetch(kok.dataset.url + yol, govde === undefined ? {} : {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': kok.dataset.token },
            body: JSON.stringify(govde)
        });
        if (yanit.status === 401) throw new Error('Oturumunuz sona ermiş. Lütfen tekrar giriş yapın.');
        if (yanit.status === 204) return null;
        if (!yanit.ok && yanit.status !== 409) throw new Error('İsteğiniz işlenemedi. Lütfen sayfayı yenileyip tekrar deneyin.');
        return yanit.json();
    }

    // Aynı anda tek istek gönderilir.
    async function gonder(yol, govde, gosterilenMetin) {
        if (mesgul) return;
        mesgulAyarla(true);
        kartlariKaldir();
        if (gosterilenMetin) mesajEkle(gosterilenMetin, 'user');
        const yaziyor = mesajEkle('', 'assistant');
        yaziyor.classList.add('ai-typing');
        yaziyor.setAttribute('aria-label', 'Hasre AI yazıyor');
        yaziyor.append(document.createElement('span'), document.createElement('span'), document.createElement('span'));
        try {
            const yanit = await istekGonder(yol, govde);
            yaziyor.remove();
            mesajEkle(yanit.text, 'assistant');
            if (yanit.proposal) kartCiz(yanit.proposal);
        } catch (hata) {
            yaziyor.remove();
            mesajEkle(hata.message.startsWith('Failed') ? 'Bağlantı kurulamadı. Lütfen tekrar deneyin.' : hata.message, 'assistant');
        } finally {
            mesgulAyarla(false);
        }
    }

    // Sayfa değişince sunucudaki kısa konuşma geçmişi geri yüklenir.
    async function geriYukle() {
        if (yuklendi) return;
        yuklendi = true;
        try {
            const durum = await istekGonder('');
            durum.messages.forEach(mesaj => mesajEkle(mesaj.content, mesaj.role === 'user' ? 'user' : 'assistant'));
            if (durum.proposal) kartCiz(durum.proposal);
        } catch { /* Geçmiş yüklenemezse boş sohbetle devam edilir. */ }
    }

    async function pencereyiAc(acik) {
        pencere.hidden = !acik;
        acmaDugmesi.setAttribute('aria-expanded', acik);
        acmaDugmesi.setAttribute('aria-label', acik ? 'Hasre AI asistanını küçült' : 'Hasre AI asistanını aç');
        if (acik) {
            await geriYukle();
            asagiKaydir();
            girdi.focus();
        }
    }

    acmaDugmesi.addEventListener('click', () => pencereyiAc(pencere.hidden));
    idIleBul('aiMinimize').addEventListener('click', () => pencereyiAc(false));
    pencere.addEventListener('keydown', olay => { if (olay.key === 'Escape') { pencereyiAc(false); acmaDugmesi.focus(); } });

    idIleBul('aiClear').addEventListener('click', async () => {
        if (mesgul) return;
        try {
            await istekGonder('/clear', {});
            mesajListesi.replaceChildren(karsilama);
        } catch (hata) { mesajEkle(hata.message, 'assistant'); }
    });

    // Anahtarlar HTML'deki data-action değerleriyle ve sunucudaki hızlı işlemlerle aynıdır.
    const islemAdlari = { pets: 'Hayvanlarım', vaccines: 'Aşı takvimim', book: 'Randevu al', slots: 'Müsait saatler', services: 'Hizmetler ve ücretler' };
    kok.querySelectorAll('[data-action]').forEach(dugme => dugme.addEventListener('click', () =>
        gonder('/chat', { action: dugme.dataset.action, message: islemAdlari[dugme.dataset.action] }, islemAdlari[dugme.dataset.action])));

    idIleBul('aiForm').addEventListener('submit', olay => {
        olay.preventDefault();
        const metin = girdi.value.trim();
        if (!metin || mesgul) return;
        girdi.value = '';
        gonder('/chat', { message: metin }, metin);
    });
})();