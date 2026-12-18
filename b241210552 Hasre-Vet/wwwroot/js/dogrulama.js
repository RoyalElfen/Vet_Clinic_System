// Sunucu kurallarının istemci tarafındaki karşılıkları (unobtrusive doğrulama).

// min/max/step gibi HTML özniteliklerinden doğan varsayılan mesajlar da Türkçe olsun.
$.extend($.validator.messages, {
    required: 'Bu alan zorunludur.',
    email: 'Geçerli bir e-posta adresi giriniz.',
    number: 'Lütfen bir sayı giriniz.',
    date: 'Geçerli bir tarih giriniz.',
    min: $.validator.format('Değer en az {0} olmalıdır.'),
    max: $.validator.format('Değer en fazla {0} olabilir.'),
    step: $.validator.format('Değer {0} adımlarıyla girilmelidir.'),
    maxlength: $.validator.format('En fazla {0} karakter giriniz.')
});
$.validator.addMethod('notpastdate', function (deger, oge, bugun) {
    return this.optional(oge) || (deger >= bugun && deger < '9999-12-31');
});
$.validator.unobtrusive.adapters.add('notpastdate', ['today'], function (options) {
    options.rules.notpastdate = options.params.today;
    options.messages.notpastdate = options.message;
});

$.validator.addMethod('timeafter', function (deger, oge, diger) {
    const baslangic = $(diger).val();
    return oge.disabled || !deger || !baslangic || deger > baslangic;
});
$.validator.unobtrusive.adapters.add('timeafter', ['other'], function (options) {
    options.rules.timeafter = options.params.other;
    options.messages.timeafter = options.message;
});

// Kapalı olmayan günlerde saat zorunludur.
$.validator.addMethod('openday', function (deger, oge, kapali) {
    return $(kapali).is(':checked') || deger !== '';
});
$.validator.unobtrusive.adapters.add('openday', ['closed'], function (options) {
    options.rules.openday = options.params.closed;
    options.messages.openday = options.message;
});

// Fotoğraf türü ve boyutu (asıl kontrol sunucuda yapılır).
$.validator.addMethod('photo', function (deger, oge) {
    const dosya = oge.files && oge.files[0];
    return !dosya || (/\.(jpe?g|png|webp)$/i.test(dosya.name) && dosya.size <= 2 * 1024 * 1024);
});
$.validator.unobtrusive.adapters.addBool('photo');

$.validator.addMethod('notfuturedate', function (deger, oge, bugun) {
    return this.optional(oge) || (deger >= '0001-01-02' && deger <= bugun);
});
$.validator.unobtrusive.adapters.add('notfuturedate', ['today'], function (options) {
    options.rules.notfuturedate = options.params.today;
    options.messages.notfuturedate = options.message;
});

$.validator.addMethod('dateafter', function (deger, oge, digerAd) {
    const diger = oge.form.elements.namedItem(digerAd);
    return this.optional(oge) || !diger || !diger.value || deger > diger.value;
});
$.validator.unobtrusive.adapters.add('dateafter', ['other'], function (options) {
    options.rules.dateafter = options.params.other;
    options.messages.dateafter = options.message;
});
