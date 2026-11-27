/*
 * Toplu giriş ekranları (Gönderim Girişi / İstatistik Girişi) — form[data-ist-giris].
 * Arama, süzme, sıralama, kutu hesabı, özet, Enter ile sonraki satıra geçiş, çıkış uyarısı.
 * Alan adları (Rows[i].TestID / Rows[i].Amount / ConflictMode) sunucuyla aynıdır.
 */
(function () {
    'use strict';
    var form = document.querySelector('form[data-ist-giris]');
    if (!form) return;

    var tr = 'tr-TR';
    var tablo = form.querySelector('#tbl');
    var tbody = tablo.querySelector('tbody');
    var satirlar = Array.from(tbody.querySelectorAll('tr'));
    var q = form.querySelector('#q'), filtre = form.querySelector('#filtre');
    var dolu = form.querySelector('#filledCount'), toplam = form.querySelector('#totalAmount');
    var kaydet = form.querySelector('#btnSubmit'), bos = form.querySelector('#bosSonuc');

    function deger(trEl) { var i = trEl.querySelector('.js-amount'); return Math.max(0, parseInt(i && i.value, 10) || 0); }

    // ── Çakışma seçimi açıklaması ──
    form.querySelectorAll('input[name="ConflictMode"][type="radio"]').forEach(function (r) {
        r.addEventListener('change', function () {
            form.querySelectorAll('[data-not]').forEach(function (n) { n.hidden = n.dataset.not !== r.value; });
        });
    });

    // ── Satır görünümü + kutu hesabı ──
    function satirGuncelle(trEl) {
        var v = deger(trEl);
        trEl.classList.toggle('ist-dolu', v > 0);
        var kba = parseInt(trEl.dataset.kba, 10) || 0;
        var bilgi = trEl.querySelector('.js-kutu-text');
        if (bilgi && kba > 0) {
            if (v > 0) {
                var tam = Math.floor(v / kba), kalan = v % kba;
                bilgi.innerHTML = kalan === 0
                    ? '= <strong>' + tam + ' kutu</strong>'
                    : '≈ <strong>' + (v / kba).toLocaleString(tr, { maximumFractionDigits: 2 }) + ' kutu</strong> (' + tam + ' tam + ' + kalan + ' adet)';
            } else {
                bilgi.textContent = bilgi.dataset.varsayilan || (kba + ' adet/kutu');
            }
        }
    }

    function ozet() {
        var n = 0, t = 0;
        satirlar.forEach(function (s) { var v = deger(s); if (v > 0) { n++; t += v; } });
        dolu.textContent = n;
        toplam.textContent = t.toLocaleString(tr);
        kaydet.disabled = n === 0;
    }

    // ── Süzme ──
    function suz() {
        var s = (q.value || '').trim().toLocaleLowerCase(tr), m = filtre ? filtre.value : 'all', gorunen = 0;
        satirlar.forEach(function (r) {
            var v = deger(r) > 0, ok = !s || r.dataset.testname.indexOf(s) !== -1 || r.dataset.sutcode.indexOf(s) !== -1;
            if (ok) {
                if (m === 'filled') ok = v;
                else if (m === 'empty') ok = !v;
                else if (m === 'adet' || m === 'kutu') ok = r.dataset.tip === m;
            }
            r.hidden = !ok; if (ok) gorunen++;
        });
        if (bos) bos.hidden = gorunen > 0;
    }

    // ── Sıralama ──
    var sira = { k: null, y: 1 };
    tablo.querySelectorAll('[data-sort]').forEach(function (th) {
        th.addEventListener('click', function () {
            var k = th.dataset.sort;
            sira.y = sira.k === k ? -sira.y : 1; sira.k = k;
            satirlar.slice().sort(function (a, b) {
                if (k === 'mevcut') return ((+a.dataset.mevcut + deger(a)) - (+b.dataset.mevcut + deger(b))) * sira.y;
                return String(a.dataset[k] || '').localeCompare(String(b.dataset[k] || ''), tr) * sira.y;
            }).forEach(function (r, i) { tbody.appendChild(r); var no = r.querySelector('.ist-no'); if (no) no.textContent = i + 1; });
            tablo.querySelectorAll('[data-sort]').forEach(function (h) {
                var a = h === th; h.classList.toggle('ist-sirali', a);
                h.querySelector('.ist-yon').textContent = a ? (sira.y === 1 ? '▲' : '▼') : '⇅';
            });
        });
    });

    // ── Girişler ──
    tbody.addEventListener('input', function (e) {
        if (!e.target.classList.contains('js-amount')) return;
        satirGuncelle(e.target.closest('tr')); ozet();
    });
    // Enter: formu göndermek yerine görünen bir sonraki kutuya geç
    tbody.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' || !e.target.classList.contains('js-amount')) return;
        e.preventDefault();
        var kutular = Array.from(tbody.querySelectorAll('tr:not([hidden]) .js-amount'));
        var i = kutular.indexOf(e.target);
        var sonraki = kutular[i + (e.shiftKey ? -1 : 1)];
        if (sonraki) { sonraki.focus(); sonraki.select(); }
    });
    // Tekerlek ile sayının kazara değişmesini engelle
    tbody.addEventListener('wheel', function (e) { if (e.target.classList.contains('js-amount') && document.activeElement === e.target) e.target.blur(); }, { passive: true });

    var t;
    q.addEventListener('input', function () { clearTimeout(t); t = setTimeout(suz, 120); });
    if (filtre) filtre.addEventListener('change', suz);

    var temizle = form.querySelector('#hepsiniTemizle');
    if (temizle) temizle.addEventListener('click', function () {
        if (!satirlar.some(function (s) { return deger(s) > 0; })) return;
        if (!confirm('Bütün girişler temizlensin mi?')) return;
        satirlar.forEach(function (s) { var i = s.querySelector('.js-amount'); if (i) i.value = ''; satirGuncelle(s); });
        ozet(); suz();
    });

    // ── Çıkış uyarısı + çift gönderim koruması ──
    window.addEventListener('beforeunload', function (e) {
        if (form.dataset.gonderildi) return;
        if (satirlar.some(function (s) { return deger(s) > 0; })) { e.preventDefault(); e.returnValue = ''; }
    });
    form.addEventListener('submit', function (e) {
        if (form.dataset.gonderildi) { e.preventDefault(); return; }
        form.dataset.gonderildi = '1';
        kaydet.disabled = true;
        kaydet.innerHTML = '<span class="spinner-border spinner-border-sm"></span> Kaydediliyor…';
    });

    satirlar.forEach(satirGuncelle);
    ozet(); suz();
})();
