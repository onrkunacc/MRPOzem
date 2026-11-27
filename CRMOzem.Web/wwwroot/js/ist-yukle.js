/*
 * Toplu yükleme ekranları (form[data-ist-yukle]) — şablon indirme, dosya seçme / sürükle-bırak,
 * onay kutusu ve çift gönderim koruması.
 */
(function () {
    'use strict';
    var form = document.querySelector('form[data-ist-yukle]');
    if (!form) return;

    var hastane = form.querySelector('select[name="HospitalID"]');
    var ay = form.querySelector('[name="Month"]');
    var dosya = form.querySelector('#fileInput');
    var kutu = form.querySelector('#fileDrop');
    var yazi = form.querySelector('#fileText');
    var varsayilan = yazi ? yazi.textContent : '';

    // Şablon indir
    var sablon = form.querySelector('#sablonIndir');
    if (sablon) sablon.addEventListener('click', function () {
        if (!hastane.value) { alert('Önce hastane seçin.'); hastane.focus(); return; }
        window.location.href = form.dataset.sablonUrl + '?hospitalId=' + encodeURIComponent(hastane.value) + '&month=' + encodeURIComponent(ay ? ay.value : '');
    });

    function goster() {
        var f = dosya.files && dosya.files[0];
        if (f) {
            yazi.textContent = f.name + ' · ' + (f.size / 1024).toLocaleString('tr-TR', { maximumFractionDigits: 1 }) + ' KB';
            kutu.classList.add('ist-secildi');
        } else {
            yazi.textContent = varsayilan;
            kutu.classList.remove('ist-secildi');
        }
    }
    if (dosya) dosya.addEventListener('change', goster);

    // Sürükle-bırak
    if (kutu && dosya) {
        ['dragenter', 'dragover'].forEach(function (t) {
            kutu.addEventListener(t, function (e) { e.preventDefault(); kutu.classList.add('ist-surukle'); });
        });
        ['dragleave', 'drop'].forEach(function (t) {
            kutu.addEventListener(t, function (e) { e.preventDefault(); kutu.classList.remove('ist-surukle'); });
        });
        kutu.addEventListener('drop', function (e) {
            if (e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files.length) {
                dosya.files = e.dataTransfer.files;
                goster();
            }
        });
    }

    form.addEventListener('submit', function (e) {
        if (hastane && !hastane.value) { e.preventDefault(); alert('Önce hastane seçin.'); hastane.focus(); return; }
        if (dosya && !(dosya.files && dosya.files.length)) { e.preventDefault(); alert('Önce dosya seçin.'); return; }
        var b = form.querySelector('#onizleBtn');
        if (b) { b.disabled = true; b.innerHTML = '<span class="spinner-border spinner-border-sm"></span> Okunuyor…'; }
    });

    // Önizleme: onay kutusu → Kaydet
    var onay = document.getElementById('confirmSave'), kaydet = document.getElementById('btnSave');
    if (onay && kaydet) onay.addEventListener('change', function () { kaydet.disabled = !onay.checked; });
    var onayForm = document.getElementById('confirmForm');
    if (onayForm) onayForm.addEventListener('submit', function (e) {
        if (onayForm.dataset.gonderildi) { e.preventDefault(); return; }
        onayForm.dataset.gonderildi = '1';
        if (kaydet) { setTimeout(function () { kaydet.disabled = true; }, 0); kaydet.innerHTML = '<span class="spinner-border spinner-border-sm"></span> Kaydediliyor…'; }
    });
})();
