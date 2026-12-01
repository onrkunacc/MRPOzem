/*
 * Kota Gider Hesaplama — ortak yardımcılar
 *   form[data-kg-dosya-form] : dosya seçme / sürükle-bırak, çift gönderim koruması
 *   kgAra(...)              : tablo içinde arama
 *   kgSayi / kgPara         : Türkçe sayı okuma ve biçimleme
 */
(function () {
    'use strict';

    document.querySelectorAll('form[data-kg-dosya-form]').forEach(function (form) {
        var input = form.querySelector('input[type=file]');
        var kutu = form.querySelector('.kg-dosya');
        var yazi = form.querySelector('[data-kg-dosya-yazi]');
        if (!input || !kutu) return;
        var ilk = yazi ? yazi.textContent : '';

        function goster() {
            var f = input.files && input.files[0];
            kutu.classList.toggle('secildi', !!f);
            if (yazi) yazi.textContent = f ? f.name + ' · ' + (f.size / 1024).toLocaleString('tr-TR', { maximumFractionDigits: 0 }) + ' KB' : ilk;
        }
        input.addEventListener('change', goster);
        ['dragenter', 'dragover'].forEach(function (t) { kutu.addEventListener(t, function (e) { e.preventDefault(); kutu.classList.add('surukle'); }); });
        ['dragleave', 'drop'].forEach(function (t) { kutu.addEventListener(t, function (e) { e.preventDefault(); kutu.classList.remove('surukle'); }); });
        kutu.addEventListener('drop', function (e) {
            if (e.dataTransfer && e.dataTransfer.files.length) { input.files = e.dataTransfer.files; goster(); }
        });

        form.addEventListener('submit', function (e) {
            if (!(input.files && input.files.length)) { e.preventDefault(); kutu.classList.add('surukle'); setTimeout(function () { kutu.classList.remove('surukle'); }, 600); return; }
            if (form.dataset.gonderildi) { e.preventDefault(); return; }
            form.dataset.gonderildi = '1';
            var b = form.querySelector('button[type=submit]');
            if (b) { b.disabled = true; b.innerHTML = '<i class="fas fa-spinner fa-spin"></i> İşleniyor…'; }
        });
    });

    window.kgAra = function (inputId, satirSecici, sayacId, bosId, birim) {
        var q = document.getElementById(inputId);
        if (!q) return;
        var satirlar = Array.from(document.querySelectorAll(satirSecici));
        var sayac = document.getElementById(sayacId), bos = document.getElementById(bosId);
        var t;
        q.addEventListener('input', function () {
            clearTimeout(t);
            t = setTimeout(function () {
                var s = q.value.trim().toLocaleLowerCase('tr-TR'), n = 0;
                satirlar.forEach(function (r) { var ok = !s || (r.dataset.ara || '').indexOf(s) !== -1; r.hidden = !ok; if (ok) n++; });
                if (sayac) sayac.textContent = (s ? n + ' / ' : '') + satirlar.length + ' ' + (birim || 'satır');
                if (bos) bos.hidden = n > 0;
            }, 120);
        });
    };

    /** "1.234,56" / "1,234.56" / "12.5" → sayı; boşsa null */
    window.kgSayi = function (s) {
        if (s == null) return null;
        s = String(s).replace(/[^\d.,-]/g, '');
        if (!s) return null;
        var n = s.lastIndexOf('.'), v = s.lastIndexOf(',');
        if (n >= 0 && v >= 0) s = v > n ? s.replace(/\./g, '').replace(',', '.') : s.replace(/,/g, '');
        else if (v >= 0) s = (s.match(/,/g).length > 1) ? s.replace(/,/g, '') : s.replace(',', '.');
        else if (n >= 0 && (s.match(/\./g).length > 1)) s = s.replace(/\./g, '');
        var d = parseFloat(s);
        return isNaN(d) ? null : d;
    };
    window.kgPara = function (d, kesir) {
        kesir = kesir == null ? 2 : kesir;
        return Number(d || 0).toLocaleString('tr-TR', { minimumFractionDigits: kesir, maximumFractionDigits: kesir });
    };
})();
