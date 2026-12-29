/*
 * Fatura Kontrol — sekmeler, arama, toplu seçim, karar diyaloğu, dosya bırakma, tanım önerileri.
 * Bağımlılık yok (diyalog kapatma cihaz-takip.js'te).
 */
(function () {
    'use strict';
    function kucuk(s) {
        return (s || '').toLocaleLowerCase('tr-TR').replace(/ı/g, 'i').replace(/ğ/g, 'g').replace(/ü/g, 'u')
            .replace(/ş/g, 's').replace(/ö/g, 'o').replace(/ç/g, 'c').replace(/\u0307/g, '');
    }
    function hepsi(sec, kok) { return Array.prototype.slice.call((kok || document).querySelectorAll(sec)); }

    // ── Aylık kontrol ──────────────────────────────────────────
    var kok = document.querySelector('[data-fk-kontrol]');
    if (kok) {
        var sekmeler = hepsi('[data-fk-sekme]', kok), paneller = hepsi('[data-fk-panel]', kok);
        var ara = kok.querySelector('[data-fk-ara]'), bulunamadi = kok.querySelector('[data-fk-bulunamadi]');
        var aktif = null;

        var suz = function () {
            var q = kucuk(ara ? ara.value.trim() : ''), n = 0, toplam = 0;
            paneller.forEach(function (p) {
                if (p.hidden) return;
                hepsi('.fk-kart', p).forEach(function (k) {
                    var d = k.hasAttribute('data-ara') ? k : k.querySelector('[data-ara]');
                    var ok = !q || kucuk(d ? d.getAttribute('data-ara') : k.textContent).indexOf(q) >= 0;
                    k.hidden = !ok; toplam++; if (ok) n++;
                });
            });
            if (bulunamadi) bulunamadi.hidden = !(q && toplam > 0 && n === 0);
        };
        var ac = function (id, yaz) {
            if (!sekmeler.some(function (s) { return s.dataset.fkSekme === id; })) id = kok.dataset.ilk;
            aktif = id;
            sekmeler.forEach(function (s) { var a = s.dataset.fkSekme === id; s.classList.toggle('aktif', a); s.setAttribute('aria-selected', a); });
            paneller.forEach(function (p) { p.hidden = p.dataset.fkPanel !== id; });
            if (yaz) history.replaceState(null, '', '#' + id);
            suz();
        };
        if (sekmeler.length) {
            sekmeler.forEach(function (s) { s.addEventListener('click', function () { ac(s.dataset.fkSekme, true); }); });
            // Karar verilince dönülen sekme boşaldıysa sıradaki işe geç
            var h = location.hash.slice(1), hs = sekmeler.filter(function (s) { return s.dataset.fkSekme === h; })[0];
            ac(hs && !hs.classList.contains('fk-sifir') ? h : kok.dataset.ilk, false);
            if (ara) ara.addEventListener('input', suz);
        }

        // Toplu seçim
        var kutular = hepsi('[data-fk-sec]', kok), hepsiK = kok.querySelector('[data-fk-hepsi]'), onay = kok.querySelector('[data-fk-onay]');
        var say = function () {
            var n = kutular.filter(function (k) { return k.checked; }).length;
            if (onay) { onay.disabled = n === 0; onay.querySelector('span').textContent = n ? n + ' faturayı onayla' : 'Seçilenleri onayla'; }
            if (hepsiK) { hepsiK.checked = n > 0 && n === kutular.length; hepsiK.indeterminate = n > 0 && n < kutular.length; }
        };
        kutular.forEach(function (k) { k.addEventListener('click', function (e) { e.stopPropagation(); }); k.addEventListener('change', say); });
        if (hepsiK) hepsiK.addEventListener('change', function () { kutular.forEach(function (k) { if (!k.closest('.fk-kart').hidden) k.checked = hepsiK.checked; }); say(); });
        say();

        // Karar diyaloğu
        var dlg = document.getElementById('fkKarar');
        if (dlg) {
            var form = dlg.querySelector('form'), alanlar = dlg.querySelector('[data-fk-alanlar]'), baslik = dlg.querySelector('[data-fk-baslik]');
            var notK = dlg.querySelector('[data-fk-not]'), ayK = dlg.querySelector('[data-fk-ay]'), not = notK.querySelector('textarea');
            var goster = function (url, metin, veri, notZorunlu, ay) {
                form.action = url; baslik.textContent = metin; alanlar.innerHTML = '';
                veri.forEach(function (v) { var i = document.createElement('input'); i.type = 'hidden'; i.name = v[0]; i.value = v[1]; alanlar.appendChild(i); });
                notK.hidden = !!ay; ayK.hidden = !ay; not.value = ''; not.required = !!notZorunlu;
                notK.querySelector('label').textContent = notZorunlu ? 'Gerekçe' : 'Not (isteğe bağlı)';
                dlg.showModal();
            };
            document.addEventListener('click', function (e) {
                var b = e.target.closest('[data-fk-karar]');
                if (b) return goster(form.dataset.kararUrl, b.dataset.no + (b.dataset.fkKarar === '1' ? ' farkıyla kabul edilsin' : ' için itiraz'), [['id', b.dataset.id], ['karar', b.dataset.fkKarar]], true);
                b = e.target.closest('[data-fk-gelmedi]');
                if (b) return goster(form.dataset.gelmediUrl, b.dataset.no + (b.dataset.fkGelmedi === '1' ? ' tedarikçiye soruldu' : ' bu ay beklenmiyor'),
                    [['karar', b.dataset.fkGelmedi]].concat(b.dataset.idler.split(',').map(function (x) { return ['kalemIdler', x]; })), false);
                b = e.target.closest('[data-fk-donem]');
                if (b) goster(form.dataset.donemUrl, b.dataset.no + ' hangi ayın faturası?', [['id', b.dataset.fkDonem]], false, true);
            });
        }
    }

    // ── Yükleme ────────────────────────────────────────────────
    var yf = document.querySelector('[data-fk-yukle]');
    if (yf) {
        var kutu = yf.querySelector('[data-fk-birak]'), girdi = kutu.querySelector('input[type=file]'), ad = yf.querySelector('[data-fk-dosya-ad]'), btn = yf.querySelector('[data-fk-yukle-btn]');
        var yaz = function () {
            var l = Array.prototype.slice.call(girdi.files), b = l.reduce(function (t, f) { return t + f.size; }, 0);
            btn.disabled = l.length === 0;
            if (l.length) ad.textContent = (l.length === 1 ? l[0].name : l.length + ' dosya') + ' · ' + (b / 1048576).toFixed(1).replace('.', ',') + ' MB';
        };
        girdi.addEventListener('change', yaz);
        ['dragenter', 'dragover'].forEach(function (o) { kutu.addEventListener(o, function (e) { e.preventDefault(); kutu.classList.add('ustunde'); }); });
        ['dragleave', 'drop'].forEach(function (o) { kutu.addEventListener(o, function (e) { e.preventDefault(); kutu.classList.remove('ustunde'); }); });
        kutu.addEventListener('drop', function (e) { if (e.dataTransfer && e.dataTransfer.files.length) { girdi.files = e.dataTransfer.files; yaz(); } });
        yf.addEventListener('submit', function () { btn.disabled = true; btn.querySelector('span').textContent = 'Okunuyor…'; });
    }

    // ── Tanım önerileri ────────────────────────────────────────
    hepsi('.fk-oneri').forEach(function (f) {
        var dosya = f.querySelector('[data-fk-dosya]'), hastane = f.querySelector('select[name=HospitalID]');
        var yeni = function () {
            var a = !!dosya && dosya.value === '0';
            hepsi('[data-fk-yeni]', f).forEach(function (x) { x.hidden = !a; });
            var y = f.querySelector('input[name=YeniDosyaAdi]'); if (y) y.required = a;
        };
        if (dosya) {
            dosya.addEventListener('change', yeni); yeni();
            // Hastane seçilince, o hastanenin bulunduğu tek dosya varsa onu öner
            hastane.addEventListener('change', function () {
                if (dosya.value) return;
                var u = hepsi('option[data-kurumlar]', dosya).filter(function (o) { return o.dataset.kurumlar.split(',').indexOf(hastane.value) >= 0; });
                if (u.length === 1) { dosya.value = u[0].value; yeni(); }
            });
        }
        var bilgi = f.querySelector('[data-fk-secili]'), gonder = f.querySelector('button[type=submit]');
        var say = function () {
            var n = hepsi('[data-fk-satir-sec]:checked', f).length;
            bilgi.textContent = n + ' bedel seçili'; gonder.disabled = n === 0;
            hepsi('.fk-oneri-soz', f).forEach(function (s) {
                var t = hepsi('[data-fk-satir-sec]', s), c = t.filter(function (x) { return x.checked; }).length, h = s.querySelector('[data-fk-soz-sec]');
                h.checked = c === t.length; h.indeterminate = c > 0 && c < t.length;
            });
        };
        f.addEventListener('change', function (e) {
            if (e.target.matches('[data-fk-soz-sec]')) hepsi('[data-fk-satir-sec]', e.target.closest('.fk-oneri-soz')).forEach(function (x) { x.checked = e.target.checked; });
            say();
        });
        say();
    });
    // Hastane listesi uzun; satırdaki seçim ilk dokunuşta doldurulur
    var sablon = document.getElementById('fkHastaneler');
    if (sablon) {
        var doldur = function (e) {
            var s = e.target;
            if (!s.matches || !s.matches('select[data-fk-hastane]') || s.dataset.dolu) return;
            s.dataset.dolu = '1'; s.innerHTML = ''; s.appendChild(sablon.content.cloneNode(true)); s.value = '';
        };
        document.addEventListener('pointerdown', doldur, true);
        document.addEventListener('focusin', doldur);
    }
})();
