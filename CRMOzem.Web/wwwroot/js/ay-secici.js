/*
 * Ay seçici (_AySecici partial'ı) — ‹ / › okları ve otomatik gönderme.
 * select[data-ay-secici] değerleri "yyyy-MM"; liste yeniden eskiye sıralı.
 */
(function () {
    'use strict';

    function aylar(sel) {
        return Array.from(sel.options).map(function (o) { return o.value; }).filter(Boolean).sort(); // eskiden yeniye
    }

    function oklariGuncelle(sel) {
        var kap = sel.closest('.ym-ay-secici');
        if (!kap) return;
        var liste = aylar(sel), i = liste.indexOf(sel.value);
        var geri = kap.querySelector('[data-ay-yon="-1"]'), ileri = kap.querySelector('[data-ay-yon="1"]');
        if (sel.disabled) { if (geri) geri.disabled = true; if (ileri) ileri.disabled = true; return; }
        if (geri) geri.disabled = liste.length === 0 || i === 0;
        if (ileri) ileri.disabled = liste.length === 0 || (i !== -1 && i === liste.length - 1);
    }

    document.addEventListener('click', function (e) {
        var btn = e.target.closest('[data-ay-yon]');
        if (!btn) return;
        var kap = btn.closest('.ym-ay-secici');
        var sel = kap && kap.querySelector('select[data-ay-secici]');
        if (!sel || sel.disabled) return;
        var liste = aylar(sel);
        if (!liste.length) return;
        var yon = parseInt(btn.getAttribute('data-ay-yon'), 10);
        var i = liste.indexOf(sel.value);
        var yeni = i === -1 ? liste.length - 1 : Math.min(liste.length - 1, Math.max(0, i + yon));
        if (liste[yeni] === sel.value) return;
        sel.value = liste[yeni];
        sel.dispatchEvent(new Event('change', { bubbles: true }));
    });

    document.addEventListener('change', function (e) {
        var sel = e.target;
        if (!sel.matches || !sel.matches('select[data-ay-secici]')) return;
        oklariGuncelle(sel);
        if (sel.dataset.otomatik === '1' && sel.form) sel.form.submit();
    });

    function hepsi() { document.querySelectorAll('select[data-ay-secici]').forEach(oklariGuncelle); }
    window.ozemAySecici = { guncelle: hepsi };
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', hepsi); else hepsi();
})();
