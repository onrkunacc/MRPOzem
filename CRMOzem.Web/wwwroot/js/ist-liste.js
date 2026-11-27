/*
 * İstatistik / Gönderim listeleri (_ListeGovde) — tarayıcı içi süzme, sıralama, sayfalama.
 * Veri satırı: { id, hospitalID, hospitalName, testID, testName, ay: "yyyy-MM", adet }
 */
function istListe(ayar) {
    'use strict';
    var tr = 'tr-TR';
    var veri = ayar.veri || [];
    var $ = function (id) { return document.getElementById(id); };
    var el = {
        q: $('q'), hastane: $('hospitalId'), test: $('testId'), bas: $('basAy'), bit: $('bitAy'),
        temizle: $('temizle'), tbody: document.querySelector('#liste tbody'), thead: document.querySelector('#liste thead'),
        sayfaBilgi: $('sayfaBilgi'), sayfalar: $('sayfalar'), boy: $('sayfaBoyu'), silForm: $('silForm')
    };
    var durum = { sirala: 'ay', yon: 'desc', sayfa: 1 };

    var ayAdlari = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık'];
    function ayYazi(k) { var p = (k || '').split('-'); return p.length === 2 ? ayAdlari[parseInt(p[1], 10) - 1] + ' ' + p[0] : k; }
    function kacis(s) { return String(s == null ? '' : s).replace(/[&<>"']/g, function (m) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m]; }); }
    function sayi(n) { return Number(n || 0).toLocaleString(tr); }

    // Seçenekleri doldur
    function doldur(sel, alan, ad) {
        var m = new Map();
        veri.forEach(function (x) { m.set(x[alan], x[ad]); });
        Array.from(m.entries()).sort(function (a, b) { return String(a[1]).localeCompare(String(b[1]), tr); })
            .forEach(function (e) { var o = document.createElement('option'); o.value = e[0]; o.textContent = e[1]; sel.appendChild(o); });
    }
    doldur(el.hastane, 'hospitalID', 'hospitalName');
    doldur(el.test, 'testID', 'testName');

    function suz() {
        var q = (el.q.value || '').trim().toLocaleLowerCase(tr);
        var h = el.hastane.value, t = el.test.value, b = el.bas.value, s = el.bit.value;
        return veri.filter(function (x) {
            if (h && String(x.hospitalID) !== h) return false;
            if (t && String(x.testID) !== t) return false;
            if (b && x.ay < b) return false;
            if (s && x.ay > s) return false;
            if (q && (x.hospitalName + ' ' + x.testName).toLocaleLowerCase(tr).indexOf(q) === -1) return false;
            return true;
        });
    }

    function sirala(l) {
        var k = durum.sirala, y = durum.yon === 'asc' ? 1 : -1;
        return l.slice().sort(function (a, b) {
            var va = a[k], vb = b[k];
            if (k === 'adet') return ((va || 0) - (vb || 0)) * y;
            var c = String(va).localeCompare(String(vb), tr) * y;
            if (c !== 0 || k === 'ay') return c || String(a.hospitalName).localeCompare(String(b.hospitalName), tr);
            return String(b.ay).localeCompare(String(a.ay));
        });
    }

    function ozet(l) {
        var top = 0, hs = new Set(), ts = new Set();
        l.forEach(function (x) { top += x.adet || 0; hs.add(x.hospitalID); ts.add(x.testID); });
        $('kpiToplam').textContent = sayi(top);
        $('kpiHastane').textContent = hs.size;
        $('kpiTest').textContent = ts.size;
        $('kpiKayit').textContent = sayi(l.length);
        var b = el.bas.value, s = el.bit.value;
        $('kpiDonem').textContent = !b && !s ? 'tüm aylar' : b === s ? ayYazi(b) : (b ? ayYazi(b) : 'ilk ay') + ' – ' + (s ? ayYazi(s) : 'son ay');
    }

    function satir(x) {
        var islem = ayar.duzenlenebilir
            ? '<a class="ym-ikon-btn" title="Düzenle" href="' + ayar.duzenleUrl + '/' + x.id + '"><i class="fe fe-edit-2"></i></a>' +
              '<button type="button" class="ym-ikon-btn ist-sil" title="Sil" data-sil="' + x.id + '" data-ad="' + kacis(x.hospitalName + ' · ' + x.testName + ' · ' + ayYazi(x.ay)) + '"><i class="fe fe-trash-2"></i></button>'
            : '';
        return '<tr>' +
            '<td><b>' + kacis(x.hospitalName) + '</b></td>' +
            '<td>' + kacis(x.testName) + '</td>' +
            '<td class="ist-ay">' + kacis(ayYazi(x.ay)) + '</td>' +
            '<td class="ym-sayi-h ist-adet">' + sayi(x.adet) + '</td>' +
            '<td class="ist-islem">' + islem + '</td></tr>';
    }

    function ciz() {
        var l = sirala(suz());
        ozet(l);
        var boy = parseInt(el.boy.value, 10) || 20;
        var top = Math.max(1, Math.ceil(l.length / boy));
        if (durum.sayfa > top) durum.sayfa = top;
        var bas = (durum.sayfa - 1) * boy, parca = l.slice(bas, bas + boy);

        el.tbody.innerHTML = parca.length
            ? parca.map(satir).join('')
            : '<tr><td colspan="5" class="ym-bos"><i class="fe fe-inbox"></i> Bu süzgeçle kayıt yok.</td></tr>';

        el.sayfaBilgi.textContent = l.length ? (bas + 1) + '–' + Math.min(bas + boy, l.length) + ' / ' + sayi(l.length) + ' kayıt' : '0 kayıt';
        el.sayfalar.innerHTML = '';
        function dugme(etiket, s, pasif) {
            var b = document.createElement('button');
            b.type = 'button'; b.className = 'ym-btn ym-btn-kucuk'; b.textContent = etiket; b.disabled = pasif;
            b.addEventListener('click', function () { durum.sayfa = s; ciz(); el.thead.scrollIntoView({ block: 'nearest' }); });
            el.sayfalar.appendChild(b);
        }
        if (top > 1) {
            dugme('‹ Önceki', durum.sayfa - 1, durum.sayfa <= 1);
            var sp = document.createElement('span'); sp.className = 'ym-soluk'; sp.textContent = durum.sayfa + ' / ' + top; el.sayfalar.appendChild(sp);
            dugme('Sonraki ›', durum.sayfa + 1, durum.sayfa >= top);
        }

        el.thead.querySelectorAll('[data-sirala]').forEach(function (th) {
            var aktif = th.dataset.sirala === durum.sirala;
            th.classList.toggle('ist-sirali', aktif);
            th.querySelector('.ist-yon').textContent = aktif ? (durum.yon === 'asc' ? '▲' : '▼') : '⇅';
            th.setAttribute('aria-sort', aktif ? (durum.yon === 'asc' ? 'ascending' : 'descending') : 'none');
        });
    }

    function yeniden() { durum.sayfa = 1; ciz(); }

    // Olaylar
    var zaman;
    el.q.addEventListener('input', function () { clearTimeout(zaman); zaman = setTimeout(yeniden, 150); });
    [el.hastane, el.test, el.boy].forEach(function (s) { s.addEventListener('change', yeniden); });
    // Başlangıç seçilip bitiş boşsa: tek ay. Bitiş başlangıçtan önce olamaz.
    el.bas.addEventListener('change', function () {
        if (el.bas.value && (!el.bit.value || el.bit.value < el.bas.value)) el.bit.value = el.bas.value;
        window.ozemAySecici && window.ozemAySecici.guncelle(); yeniden();
    });
    el.bit.addEventListener('change', function () {
        if (el.bit.value && el.bas.value && el.bit.value < el.bas.value) el.bas.value = el.bit.value;
        window.ozemAySecici && window.ozemAySecici.guncelle(); yeniden();
    });

    function enYakin(sel, k, yukari) {
        var v = Array.from(sel.options).map(function (o) { return o.value; }).filter(Boolean).sort();
        if (!v.length) return '';
        if (v.indexOf(k) !== -1) return k;
        var a = v.filter(function (x) { return yukari ? x >= k : x <= k; });
        return a.length ? (yukari ? a[0] : a[a.length - 1]) : (yukari ? v[v.length - 1] : v[0]);
    }
    document.querySelectorAll('[data-liste-donem]').forEach(function (b) {
        b.addEventListener('click', function () {
            var v = Array.from(el.bit.options).map(function (o) { return o.value; }).filter(Boolean).sort();
            if (!v.length) return;
            var son = v[v.length - 1], sy = parseInt(son.slice(0, 4), 10), sa = parseInt(son.slice(5, 7), 10);
            var bas;
            if (b.dataset.listeDonem === 'bu') bas = son;
            else if (b.dataset.listeDonem === 'yil') bas = sy + '-01';
            else { var d = new Date(sy, sa - parseInt(b.dataset.listeDonem, 10), 1); bas = d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0'); }
            el.bas.value = enYakin(el.bas, bas, true);
            el.bit.value = son;
            window.ozemAySecici && window.ozemAySecici.guncelle(); yeniden();
        });
    });

    el.temizle.addEventListener('click', function () {
        el.q.value = ''; el.hastane.value = ''; el.test.value = ''; el.bas.value = ''; el.bit.value = '';
        durum.sirala = 'ay'; durum.yon = 'desc';
        window.ozemAySecici && window.ozemAySecici.guncelle(); yeniden();
    });

    el.thead.addEventListener('click', function (e) {
        var th = e.target.closest('[data-sirala]'); if (!th) return;
        var k = th.dataset.sirala;
        if (durum.sirala === k) durum.yon = durum.yon === 'asc' ? 'desc' : 'asc';
        else { durum.sirala = k; durum.yon = (k === 'ay' || k === 'adet') ? 'desc' : 'asc'; }
        yeniden();
    });

    el.tbody.addEventListener('click', function (e) {
        var b = e.target.closest('[data-sil]'); if (!b) return;
        if (!confirm('Bu kayıt silinsin mi?\n\n' + b.dataset.ad)) return;
        el.silForm.action = ayar.silUrl + '/' + b.dataset.sil;
        el.silForm.submit();
    });

    ciz();
}
