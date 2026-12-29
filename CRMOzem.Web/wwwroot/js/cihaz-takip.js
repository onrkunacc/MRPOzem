/*
 * Cihaz Takip ekranları — arama, satır bağlantıları, otomatik süzgeç, kurum seçimi,
 * sözleşme kalem tablosu (ekle / kopyala / sil, aylık eşdeğer), diyaloglar.
 * Bağımlılık yok.
 */
(function () {
    'use strict';

    var nf2 = new Intl.NumberFormat('tr-TR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    /** Aramada büyük/küçük harf ve Türkçe karakter farkı gözetilmez ("isparta" → "ISPARTA"). */
    function kucuk(s) {
        return (s || '').toLocaleLowerCase('tr-TR')
            .replace(/ı/g, 'i').replace(/ğ/g, 'g').replace(/ü/g, 'u')
            .replace(/ş/g, 's').replace(/ö/g, 'o').replace(/ç/g, 'c').replace(/\u0307/g, '');
    }

    /** "1.234,56" · "1234,56" · "1234.56" · "1,234.56" · "386" → sayı; boşsa null; okunamazsa NaN. */
    function sayiOku(s) {
        s = (s || '').toString().trim().replace(/\s| |\$|USD|EUR|TRY/gi, '');
        if (!s) return null;
        var v = s.lastIndexOf(','), n = s.lastIndexOf('.');
        if (v >= 0 && n >= 0) s = v > n ? s.replace(/\./g, '').replace(',', '.') : s.replace(/,/g, '');
        else if (v >= 0) s = (s.split(',').length > 2) ? s.replace(/,/g, '') : s.replace(',', '.');
        else if (n >= 0) {
            var p = s.split('.');
            if (p.length > 2 || (p.length === 2 && p[1].length === 3 && p[0].length <= 3 && p[0] !== '0')) s = s.replace(/\./g, '');
        }
        var x = Number(s);
        return isFinite(x) ? x : NaN;
    }

    // ── Satıra tıklayınca aç ───────────────────────────────────
    document.addEventListener('click', function (e) {
        var tr = e.target.closest('tr[data-href]');
        if (!tr || e.target.closest('a,button,input,select,label,form')) return;
        window.location.href = tr.getAttribute('data-href');
    });

    // ── Tablo içi arama ────────────────────────────────────────
    document.querySelectorAll('[data-ct-ara]').forEach(function (inp) {
        var tablo = document.querySelector(inp.getAttribute('data-ct-ara'));
        if (!tablo) return;
        inp.addEventListener('input', function () {
            var q = kucuk(inp.value.trim()), gorunen = 0;
            tablo.querySelectorAll('tbody tr').forEach(function (tr) {
                var ok = !q || kucuk(tr.getAttribute('data-ara') || tr.textContent).indexOf(q) >= 0;
                tr.hidden = !ok;
                if (ok) gorunen++;
            });
            var kap = tablo.closest('.ym-tablo-kap');
            var bos = kap && kap.querySelector('[data-ct-bos]');
            if (bos) bos.hidden = gorunen > 0;
        });
    });

    // ── Seçince formu gönder ───────────────────────────────────
    document.querySelectorAll('[data-ct-oto]').forEach(function (el) {
        el.addEventListener('change', function () { if (el.form) el.form.submit(); });
    });

    // ── Diyaloglar ─────────────────────────────────────────────
    document.querySelectorAll('[data-ct-dialog-ac]').forEach(function (b) {
        b.addEventListener('click', function () {
            var d = document.querySelector(b.getAttribute('data-ct-dialog-ac'));
            if (d && d.showModal) d.showModal();
        });
    });
    document.querySelectorAll('[data-ct-dialog-kapat]').forEach(function (b) {
        b.addEventListener('click', function () {
            var d = b.closest('dialog');
            if (d) d.close();
        });
    });

    // ── Dosya seçilince "Oku/Yükle" düğmesini aç ───────────────
    document.querySelectorAll('[data-ct-dosya]').forEach(function (f) {
        var kap = f.closest('form') || document;
        var btn = kap.querySelector('[data-ct-excel-btn]');
        if (!btn) return;
        f.addEventListener('change', function () { btn.disabled = !f.files || f.files.length === 0; });
    });

    // ── Kurum seçimi (dosya formu) ─────────────────────────────
    document.querySelectorAll('[data-ct-kurum-sec]').forEach(function (kap) {
        var ara = kap.querySelector('[data-ct-kurum-ara]');
        var yalniz = kap.querySelector('[data-ct-kurum-yalniz]');
        var sayac = document.querySelector('[data-ct-kurum-sayac]');
        var etiketler = Array.prototype.slice.call(kap.querySelectorAll('label[data-ad]'));

        function guncelle() {
            var q = kucuk(ara ? ara.value.trim() : '');
            var n = 0;
            etiketler.forEach(function (l) {
                var cb = l.querySelector('input');
                l.classList.toggle('ct-secili', cb.checked);
                if (cb.checked) n++;
                var gor = (!q || kucuk(l.getAttribute('data-ad')).indexOf(q) >= 0) && (!yalniz || !yalniz.checked || cb.checked);
                l.hidden = !gor;
            });
            if (sayac) sayac.textContent = n + ' seçili';
        }
        kap.addEventListener('change', guncelle);
        if (ara) ara.addEventListener('input', guncelle);
        guncelle();
    });

    // ── İhale no önerisi (dosya formu) ─────────────────────────
    var ihaleNo = document.querySelector('[data-ct-ihale-no]');
    var kurumKap = document.querySelector('[data-ct-kurum-sec]');
    if (ihaleNo && kurumKap) {
        var oneriNotu = document.querySelector('[data-ct-ihale-oneri]');
        var otomatik = false;
        ihaleNo.addEventListener('input', function () { otomatik = false; if (oneriNotu) oneriNotu.hidden = true; });
        kurumKap.addEventListener('change', function () {
            if (ihaleNo.value.trim() !== '' && !otomatik) return;
            var no = '', ad = '';
            kurumKap.querySelectorAll('label[data-ihale]').forEach(function (l) {
                if (!no && l.querySelector('input').checked && l.getAttribute('data-ihale')) {
                    no = l.getAttribute('data-ihale'); ad = l.textContent.trim();
                }
            });
            ihaleNo.value = no;
            otomatik = no !== '';
            if (oneriNotu) {
                oneriNotu.hidden = !otomatik;
                oneriNotu.textContent = otomatik ? 'Hastane kaydından alındı: ' + ad : '';
            }
        });
    }

    // ── Birim seçimi: kurumun kayıtlı birimleri başta ──────────
    document.querySelectorAll('select[data-ct-birim]').forEach(function (sec) {
        var kurum = document.getElementById(sec.getAttribute('data-ct-birim'));
        var eslesme = {};
        try { eslesme = JSON.parse(sec.getAttribute('data-hb') || '{}'); } catch (e) { eslesme = {}; }
        var bos = sec.options[0];
        var tum = Array.prototype.slice.call(sec.options, 1).map(function (o) { return { id: o.value, ad: o.textContent }; });

        function kur() {
            var secili = sec.value;
            var kayitli = (kurum && eslesme[kurum.value]) ? eslesme[kurum.value].map(String) : [];
            while (sec.options.length) sec.remove(0);
            sec.appendChild(bos);
            function grup(etiket, liste) {
                if (!liste.length) return;
                var g = document.createElement('optgroup');
                g.label = etiket;
                liste.forEach(function (b) {
                    var o = document.createElement('option');
                    o.value = b.id; o.textContent = b.ad;
                    g.appendChild(o);
                });
                sec.appendChild(g);
            }
            if (kayitli.length) {
                grup('Bu kurumun birimleri', tum.filter(function (b) { return kayitli.indexOf(b.id) >= 0; }));
                grup('Diğer birimler', tum.filter(function (b) { return kayitli.indexOf(b.id) < 0; }));
            } else {
                tum.forEach(function (b) {
                    var o = document.createElement('option');
                    o.value = b.id; o.textContent = b.ad;
                    sec.appendChild(o);
                });
            }
            sec.value = secili;
            if (sec.value !== secili) sec.value = '';
        }
        if (kurum) kurum.addEventListener('change', kur);
        kur();
    });

    // ── İhale dosyasında hastaneye cihaz ekle ──────────────────
    var cd = document.getElementById('cihazDialog');
    if (cd) document.querySelectorAll('[data-ct-cihaz-ekle]').forEach(function (b) {
        b.addEventListener('click', function (e) {
            e.preventDefault();   // başlık satırı açılıp kapanmasın
            var k = document.getElementById('cdKurum');
            k.value = b.getAttribute('data-ct-cihaz-ekle');
            k.dispatchEvent(new Event('change'));   // birim listesi hastaneye göre sıralansın
            document.getElementById('cdBaslik').textContent = b.getAttribute('data-ad') + ': cihaz ekle';
            cd.showModal();
        });
    });

    var hedefHastane = /^#hastane-/.test(location.hash) && document.querySelector(location.hash);
    if (hedefHastane) hedefHastane.open = true;

    // ── Sözleşme kalem tablosu ─────────────────────────────────
    var tablo = document.querySelector('[data-ct-kalem-tablo]');
    if (tablo) {
        var govde = tablo.querySelector('tbody');
        var sablon = document.querySelector('[data-ct-kalem-sablon]');
        var sayac = document.querySelector('[data-ct-kalem-sayac]');
        var toplamEl = document.querySelector('[data-ct-aylik-toplam]');
        var pbSec = document.querySelector('[data-ct-pb]');
        var form = tablo.closest('form');

        function satirlar() { return Array.prototype.slice.call(govde.querySelectorAll('tr[data-ct-kalem]')); }

        function numarala() {
            satirlar().forEach(function (tr, i) {
                tr.querySelectorAll('[name]').forEach(function (el) {
                    el.name = el.name.replace(/^Kalemler\[(\d+|__i__)\]/, 'Kalemler[' + i + ']');
                });
                var no = tr.querySelector('[data-ct-no]');
                if (no) no.textContent = i + 1;
            });
            if (sayac) sayac.textContent = satirlar().length + ' kalem';
        }

        function hesapla() {
            var pb = pbSec ? pbSec.value : 'USD';
            var toplam = 0, hata = false;
            satirlar().forEach(function (tr) {
                var t = sayiOku(tr.querySelector('[data-ct-tutar]').value);
                var m = sayiOku(tr.querySelector('[data-ct-miktar]').value);
                var s = parseInt(tr.querySelector('[data-ct-siklik]').value, 10);
                var hedef = tr.querySelector('[data-ct-aylik]');
                if (m === null) m = 1;
                if (t === null) { hedef.textContent = ''; return; }
                if (isNaN(t) || isNaN(m)) { hedef.textContent = 'sayı okunamadı'; hata = true; return; }
                var donem = t * m;
                if (s === 0) { hedef.textContent = 'tek sefer: ' + nf2.format(donem); return; }
                var aylik = donem / s;
                toplam += aylik;
                hedef.textContent = s === 1 ? (m !== 1 ? '= ' + nf2.format(donem) + ' / ay' : '') : '≈ ' + nf2.format(aylik) + ' / ay';
            });
            if (toplamEl) toplamEl.textContent = 'Aylık eşdeğer toplam: ' + nf2.format(toplam) + ' ' + pb + (hata ? ' (okunamayan satırlar hariç)' : '');
        }

        function yeniSatir(kaynak) {
            var tmp = document.createElement('tbody');
            tmp.innerHTML = sablon.innerHTML.trim();
            var tr = tmp.querySelector('tr');
            if (kaynak) {
                var kaynakAlanlar = kaynak.querySelectorAll('[name]');
                kaynakAlanlar.forEach(function (k) {
                    var ad = k.name.replace(/^Kalemler\[\d+\]\./, '');
                    if (ad === 'SozlesmeKalemID') return;
                    var hedef = tr.querySelector('[name$="].' + ad + '"]');
                    if (hedef) hedef.value = k.value;
                });
                // kopya: yeni fiyat dönemi bir sonraki gün başlasın diye tarihleri boşalt
                var bas = tr.querySelector('[name$="].BaslangicTarihi"]');
                var bit = tr.querySelector('[name$="].BitisTarihi"]');
                if (bas) bas.value = '';
                if (bit) bit.value = '';
                kaynak.after(tr);
            } else {
                govde.appendChild(tr);
            }
            numarala();
            hesapla();
            var ilk = tr.querySelector(kaynak ? '[data-ct-tutar]' : 'input[name$="].Tanim"]');
            if (ilk) ilk.focus();
        }

        document.querySelector('[data-ct-satir-ekle]').addEventListener('click', function () { yeniSatir(null); });

        govde.addEventListener('click', function (e) {
            var sil = e.target.closest('[data-ct-satir-sil]');
            var kop = e.target.closest('[data-ct-kopyala]');
            if (sil) {
                var tr = sil.closest('tr');
                var dolu = Array.prototype.some.call(tr.querySelectorAll('input[name$="].Tanim"], input[name$="].BirimTutar"]'), function (i) { return i.value.trim() !== ''; });
                if (dolu && !confirm('Bu kalem silinsin mi? (Kaydet\'e basınca kalıcı olur)')) return;
                tr.remove();
                if (satirlar().length === 0) yeniSatir(null);
                numarala();
                hesapla();
            } else if (kop) {
                yeniSatir(kop.closest('tr'));
            }
        });

        govde.addEventListener('input', hesapla);
        govde.addEventListener('change', hesapla);
        if (pbSec) pbSec.addEventListener('change', hesapla);
        if (form) form.addEventListener('submit', numarala);
        numarala();
        hesapla();
    }

    // ── Müşteri no: düzenle düğmesi formu doldurur ─────────────
    var mnForm = document.querySelector('[data-ct-mn-form]');
    if (mnForm) {
        var baslik = document.querySelector('[data-ct-mn-baslik]');
        var vazgec = mnForm.querySelector('[data-ct-mn-vazgec]');
        function alan(ad) { return mnForm.querySelector('[name="form.' + ad + '"]'); }
        function sifirla() {
            alan('TedarikciMusteriNoID').value = '';
            alan('MusteriNo').value = '';
            alan('Ad').value = '';
            alan('HospitalID').value = '';
            alan('Aciklama').value = '';
            if (baslik) baslik.textContent = 'Müşteri numarası ekle';
            if (vazgec) vazgec.hidden = true;
        }
        document.querySelectorAll('[data-ct-mn-duzenle]').forEach(function (b) {
            b.addEventListener('click', function () {
                var d = b.dataset;
                alan('TedarikciMusteriNoID').value = d.id;
                alan('TedarikciID').value = d.tedarikci;
                alan('MusteriNo').value = d.no;
                alan('Ad').value = d.ad || '';
                alan('HospitalID').value = d.hastane || '';
                alan('Aciklama').value = d.aciklama || '';
                if (baslik) baslik.textContent = 'Eşleşmeyi düzenle — ' + d.no;
                if (vazgec) vazgec.hidden = false;
                mnForm.scrollIntoView({ behavior: 'smooth', block: 'start' });
                alan('HospitalID').focus();
            });
        });
        if (vazgec) vazgec.addEventListener('click', sifirla);
    }
})();
