// Şifre göster / gizle
$(document).on('click', '[data-toggle-password]', function () {
    const alan = $($(this).data('toggle-password'));
    const goster = alan.attr('type') === 'password';
    alan.attr('type', goster ? 'text' : 'password');
    $(this).attr('aria-label', goster ? 'Şifreyi gizle' : 'Şifreyi göster');
    $(this).find('i').toggleClass('bi-eye', !goster).toggleClass('bi-eye-slash', goster);
});

// Silme onayı: data-confirm taşıyan formlar önce onay penceresi açar.
let bekleyenForm = null;
$(document).on('submit', 'form[data-confirm]', function (event) {
    event.preventDefault();
    bekleyenForm = this;
    $('#confirmText').text($(this).data('confirm'));
    bootstrap.Modal.getOrCreateInstance('#confirmModal').show();
});
$(document).on('click', '#confirmOk', function () {
    bekleyenForm.submit();
});

// Kapalı işaretlenen günün saat alanlarını devre dışı bırak.
function gunuDegistir(onayKutusu) {
    const satir = $(onayKutusu).closest('.day-row');
    satir.find('input[type="time"]').prop('disabled', onayKutusu.checked);
    if (onayKutusu.checked) {
        satir.find('.field-validation-error').empty();
    }
}
$(document).on('change', '[data-closed-toggle]', function () { gunuDegistir(this); });
$(function () { $('[data-closed-toggle]').each(function () { gunuDegistir(this); }); });
