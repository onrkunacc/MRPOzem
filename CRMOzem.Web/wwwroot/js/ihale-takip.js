/*
 * İhale Takip ekranları — arama/süzme, satır bağlantıları ve ihale tanım formu
 * (satır ekle/sil, toplamlar, sayı biçimi). Bağımlılık yok.
 */
(function () {
    'use strict';

    var nf0 = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0 });
    var nf2 = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    function trKucuk(s) { return (s || '').toLocaleLowerCase('tr-TR'); }

    /** "1.234,56" / "65,61" / "65.61" / "1234" → sayı; boşsa null. */
    function sayiOku(s, tam) {
        s = (s || '').toString().trim().replace(/\s/g, '');
        if (!s) return null;
        if (tam) {
            s = s.replace(/[.,](?=\d{3}(\D|$))/g, '').replace(',', '.');
        } else if (s.indexOf(',') >= 0) {
            s = s.replace(/\./g, '').replace(',', '.');
        } else if ((s.match(/\./g) || []).length > 1 || /^\d{1,3}\.\d{3}$/.test(s)) {
            s = s.replace(/\./g, '');
        }
        var n = Number(s);
        return isFinite(n) ? (tam ? Math.round(n) : n) : NaN;
    }

    // ── Arama + süzgeç ─────────────────────────────────────────
    function tabloSuz(tabloSec) {
        var tablo = document.querySelector(tabloSec);
        if (!tablo) return;
        var ara = document.querySelector('[data-iht-ara="' + tabloSec + '"]');
        var sec = document.querySelector('[data-iht-filtre="' + tabloSec + '"]');
        var q = trKucuk(ara ? ara.value.trim() : '');
        var f = sec ? sec.value : '';
        var gorunen = 0;
        tablo.querySelectorAll('tbody tr').forEach(function (tr) {
            var metinUyar = !q || trKucuk(tr.getAttribute('data-ara')).indexOf(q) >= 0;
            var filtreUyar = !f || (' ' + (tr.getAttribute('data-filtre') || '') + ' ').indexOf(' ' + f + ' ') >= 0;
            var goster = metinUyar && filtreUyar;
            tr.hidden = !goster;
            if (goster) gorunen++;
        });
        var kap = tablo.closest('.ym-tablo-kap');
        var bos = kap && kap.querySelector('[data-iht-bos]');
        if (bos) bos.hidden = gorunen > 0;
    }

    document.querySelectorAll('[data-iht-ara]').forEach(function (inp) {
        var sec = inp.getAttribute('data-iht-ara');
        inp.addEventListener('input', function () { tabloSuz(sec); });
    });
    document.querySelectorAll('[data-iht-filtre]').forEach(function (s) {
        var sec = s.getAttribute('data-iht-filtre');
        s.addEventListener('change', function () { tabloSuz(sec); });
    });
    document.querySelectorAll('[data-iht-filtre-sec]').forEach(function (b) {
        b.addEventListener('click', function () {
            var s = document.querySelector('[data-iht-filtre]');
            if (!s) return;
            s.value = b.getAttribute('data-iht-filtre-sec');
            s.dispatchEvent(new Event('change'));
            s.closest('.ym-kart').scrollIntoView({ behavior: 'smooth', block: 'start' });
        });
    });

    // ── Tıklanabilir satırlar ──────────────────────────────────
    document.addEventListener('click', function (e) {
        var tr = e.target.closest('tr.iht-satir-link');
        if (!tr || e.target.closest('a, button, input, select, label')) return;
        var href = tr.getAttribute('data-href');
        if (!href) return;
        if (e.ctrlKey || e.metaKey) window.open(href, '_blank'); else window.location.href = href;
    });

    // ── İhale tanım formu ──────────────────────────────────────
    var form = document.querySelector('[data-iht-tanim]');
    if (!form) return;

    var govde = form.querySelector('[data-iht-kalemler]');
    var sablon = document.getElementById('kalemSablon');
    var degisti = false;
    var gonderiliyor = false;

    function satirlar() { return Array.from(govde.querySelectorAll('tr[data-iht-satir]')); }

    function yenidenNumarala() {
        satirlar().forEach(function (tr, i) {
            var no = tr.querySelector('[data-iht-no]');
            if (no) no.textContent = i + 1;
            tr.querySelectorAll('input').forEach(function (inp) {
                var ad = inp.getAttribute('data-ad');
                if (!ad) {
                    var m = /^Kalemler\[\d+\]\.(.+)$/.exec(inp.name || '');
                    ad = m && m[1];
                }
                if (ad) inp.name = 'Kalemler[' + i + '].' + ad;
            });
        });
        var sayac = form.querySelector('[data-iht-kalem-sayac]');
        if (sayac) sayac.textContent = satirlar().length + ' kalem';
    }

    function hesapla() {
        var topAdet = 0, topPuan = 0, dolu = 0;
        satirlar().forEach(function (tr) {
            var p = sayiOku(tr.querySelector('[data-iht-puan]').value, false);
            var a = sayiOku(tr.querySelector('[data-iht-adet]').value, true);
            var hucre = tr.querySelector('[data-iht-toplam]');
            tr.querySelectorAll('[data-iht-ondalik], [data-iht-tam]').forEach(function (inp) {
                var v = sayiOku(inp.value, inp.hasAttribute('data-iht-tam'));
                inp.classList.toggle('iht-hatali', v !== null && (isNaN(v) || v < 0));
            });
            if (p !== null && a !== null && !isNaN(p) && !isNaN(a)) {
                hucre.textContent = nf2.format(p * a);
                topPuan += p * a;
            } else {
                hucre.textContent = '—';
            }
            if (a !== null && !isNaN(a)) { topAdet += a; if (a > 0) dolu++; }
            var kod = tr.querySelector('.iht-kod');
            var ad = tr.querySelectorAll('input')[1];
            tr.setAttribute('data-ara', trKucuk((kod ? kod.value : '') + ' ' + (ad ? ad.value : '')));
        });
        var gA = form.querySelector('[data-iht-genel-adet]');
        var gP = form.querySelector('[data-iht-genel-puan]');
        if (gA) gA.textContent = nf0.format(topAdet);
        if (gP) gP.textContent = nf2.format(topPuan);
        var oz = form.querySelector('[data-iht-ozet]');
        if (oz) oz.textContent = satirlar().length + ' kalem · ' + dolu + ' kalemde ihale miktarı var · toplam ' + nf0.format(topAdet) + ' test, ' + nf2.format(topPuan) + ' puan';
    }

    function satirEkle() {
        if (!sablon) return;
        var tr = sablon.content.firstElementChild.cloneNode(true);
        govde.appendChild(tr);
        yenidenNumarala();
        hesapla();
        var ara = form.querySelector('[data-iht-ara]');
        if (ara && ara.value) { ara.value = ''; tabloSuz('#kalemTablo'); }
        tr.querySelector('input').focus();
        degisti = true;
    }

    // ── Kaleme test bağlama ──
    var secenekSablon = document.getElementById('testSecenekSablon');
    var secenekHtml = secenekSablon ? secenekSablon.innerHTML : '';

    function testSecHazirla(sel) {
        if (sel.dataset.hazir) return;
        sel.insertAdjacentHTML('beforeend', secenekHtml);
        sel.dataset.hazir = '1';
        if (!secenekHtml.trim()) sel.options[0].textContent = 'Önce hastane seçin';
    }

    function kullanilanTestler(haric) {
        var set = {};
        satirlar().forEach(function (tr) {
            if (tr === haric) return;
            tr.querySelectorAll('[data-test-id]').forEach(function (c) { set[c.getAttribute('data-test-id')] = true; });
        });
        return set;
    }

    function bagsizGuncelle() {
        var n = 0;
        satirlar().forEach(function (tr) {
            var ad = tr.querySelectorAll('input[type="text"]')[1];
            var bos = !tr.querySelector('[data-test-id]');
            tr.classList.toggle('iht-bagsiz', bos && ad && ad.value.trim() !== '');
            if (bos && ad && ad.value.trim() !== '') n++;
        });
        var rozet = form.querySelector('[data-iht-bagsiz]');
        if (rozet) { rozet.hidden = n === 0; rozet.querySelector('span').textContent = n; }
    }

    function cipEkle(tr, id, ad, sgk) {
        var kap = tr.querySelector('.iht-test-cipler');
        if (!kap || kap.querySelector('[data-test-id="' + id + '"]')) return;
        var cip = document.createElement('span');
        cip.className = 'iht-test-cip';
        cip.setAttribute('data-test-id', id);
        var kod = (tr.querySelector('.iht-kod') || {}).value || '';
        if (sgk && kod && sgk.toUpperCase() !== kod.trim().toUpperCase()) {
            cip.classList.add('iht-kod-degisecek');
            cip.title = 'Bu testin kayıtlı SUT kodu ' + sgk + '; kaydedince bu kalemin koduyla değişecek.';
        }
        var inp = document.createElement('input');
        inp.type = 'hidden'; inp.value = id; inp.name = 'Kalemler[0].TestIdleri';
        var yazi = document.createElement('span');
        yazi.className = 'iht-test-cip-ad'; yazi.textContent = ad;
        var btn = document.createElement('button');
        btn.type = 'button'; btn.setAttribute('data-iht-test-cikar', ''); btn.setAttribute('aria-label', 'Bağlantıyı kaldır'); btn.textContent = '×';
        cip.appendChild(inp); cip.appendChild(yazi); cip.appendChild(btn);
        kap.appendChild(cip);
        yenidenNumarala();
        bagsizGuncelle();
    }

    form.addEventListener('focusin', function (e) {
        var sel = e.target.closest('[data-iht-test-ekle]');
        if (!sel) return;
        testSecHazirla(sel);
        var tr = sel.closest('tr');
        var kullanilan = kullanilanTestler(tr);
        var bu = kullanilanTestler(null);
        Array.from(sel.options).forEach(function (o) {
            if (!o.value) return;
            o.disabled = !!kullanilan[o.value] || (!!bu[o.value] && !kullanilan[o.value]);
        });
    });
    form.addEventListener('mousedown', function (e) {
        var sel = e.target.closest('[data-iht-test-ekle]');
        if (sel) testSecHazirla(sel);
    });

    form.addEventListener('change', function (e) {
        var sel = e.target.closest('[data-iht-test-ekle]');
        if (!sel || !sel.value) return;
        var o = sel.options[sel.selectedIndex];
        cipEkle(sel.closest('tr'), sel.value, o.getAttribute('data-ad') || o.textContent, o.getAttribute('data-sgk'));
        sel.value = '';
        degisti = true;
    });

    form.addEventListener('click', function (e) {
        var cikar = e.target.closest('[data-iht-test-cikar]');
        if (cikar) {
            cikar.closest('.iht-test-cip').remove();
            yenidenNumarala();
            bagsizGuncelle();
            degisti = true;
            return;
        }
        if (e.target.closest('[data-iht-satir-ekle]')) { satirEkle(); return; }
        var sil = e.target.closest('[data-iht-satir-sil]');
        if (sil) {
            var tr = sil.closest('tr');
            var dolu = Array.from(tr.querySelectorAll('input')).some(function (i) { return i.value.trim() !== ''; });
            tr.remove();
            if (satirlar().length === 0) satirEkle();
            yenidenNumarala();
            hesapla();
            bagsizGuncelle();
            if (dolu) degisti = true;
        }
    });

    form.addEventListener('input', function (e) {
        if (e.target.matches('input')) {
            degisti = true;
            if (e.target.closest('[data-iht-kalemler]')) { hesapla(); bagsizGuncelle(); }
        }
    });

    // Enter ile yanlışlıkla gönderme olmasın; tablo içinde alt satıra geçsin
    form.addEventListener('keydown', function (e) {
        if (e.key !== 'Enter' || !e.target.matches('[data-iht-kalemler] input')) return;
        e.preventDefault();
        var td = e.target.closest('td');
        var col = Array.from(td.parentNode.children).indexOf(td);
        var sonraki = td.parentNode.nextElementSibling;
        var hedef = sonraki && sonraki.children[col] && sonraki.children[col].querySelector('input');
        if (hedef) hedef.focus();
    });

    // Hastane değişince (henüz ihale miktarı yazılmadıysa) form o hastanenin test setiyle yeniden açılır
    var hastane = form.querySelector('[data-iht-hastane]');
    if (hastane) {
        hastane.addEventListener('change', function () {
            var yazili = satirlar().some(function (tr) {
                var a = sayiOku(tr.querySelector('[data-iht-adet]').value, true);
                return a !== null && a > 0;
            });
            if (!yazili && hastane.value && hastane.value !== '0') {
                degisti = false;
                window.location.href = hastane.getAttribute('data-yeni-url') + '?hospitalId=' + encodeURIComponent(hastane.value);
            }
        });
    }

    var dosya = form.querySelector('[data-iht-dosya]');
    var excelBtn = form.querySelector('[data-iht-excel-btn]');
    if (dosya && excelBtn) {
        dosya.addEventListener('change', function () { excelBtn.disabled = !dosya.files || dosya.files.length === 0; });
    }

    form.addEventListener('submit', function (e) {
        var gonderen = e.submitter;
        // Excel butonu dışında dosya gönderilmesin
        if (dosya && !(gonderen && gonderen.hasAttribute('data-iht-excel-btn'))) dosya.disabled = true;
        // Sayılar sunucunun beklediği biçimde (tr-TR: 65,61 · 1234)
        form.querySelectorAll('[data-iht-kalemler] [data-iht-ondalik]').forEach(function (inp) {
            var v = sayiOku(inp.value, false);
            if (v !== null && !isNaN(v)) inp.value = String(Math.round(v * 100) / 100).replace('.', ',');
        });
        form.querySelectorAll('[data-iht-kalemler] [data-iht-tam]').forEach(function (inp) {
            var v = sayiOku(inp.value, true);
            if (v !== null && !isNaN(v)) inp.value = String(v);
        });
        yenidenNumarala();
        gonderiliyor = true;
        form.querySelectorAll('button[type="submit"]').forEach(function (b) { b.classList.add('iht-bekle'); });
    });

    window.addEventListener('pageshow', function () {
        if (dosya) dosya.disabled = false;
        gonderiliyor = false;
        form.querySelectorAll('button[type="submit"]').forEach(function (b) { b.classList.remove('iht-bekle'); });
    });

    window.addEventListener('beforeunload', function (e) {
        if (degisti && !gonderiliyor) { e.preventDefault(); e.returnValue = ''; }
    });

    yenidenNumarala();
    hesapla();
    bagsizGuncelle();
})();
