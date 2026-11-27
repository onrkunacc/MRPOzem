/*
 * Özem — "Uygulamayı indir" (PWA kurulum yardımcısı)
 *
 * Sayfadaki [data-uygulama-kur] öğelerini düğmeye çevirir:
 *   · Chrome / Edge / Android  → tarayıcının kendi "Yükle" penceresi (beforeinstallprompt)
 *   · iPhone / iPad (Safari)   → Apple bu pencereyi desteklemez; adım adım "Ana Ekrana Ekle" anlatımı
 *   · iPhone'da Chrome/Edge    → Paylaş → Ana Ekrana Ekle (iOS 16.4+), olmazsa Safari'de aç
 *   · WhatsApp/Instagram içi   → "Safari'de açın" + bağlantıyı kopyala
 *   · Mac Safari               → Dosya › Dock'a Ekle
 * Uygulama zaten ana ekrandan açıldıysa düğmeler gizlenir.
 * iPhone'da, kurulmamışsa, ekranın altında bir kez kapatılabilir hatırlatma çıkar.
 * Kendi stilini taşır; hem _Layout hem giriş sayfasında çalışır.
 */
(function () {
    'use strict';

    var ua = navigator.userAgent || '';
    var iOS = /iPad|iPhone|iPod/.test(ua) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
    var uygulamaIci = /FBAN|FBAV|Instagram|WhatsApp|LinkedInApp|Line\/|Twitter|GSA\/|Snapchat|TikTok/i.test(ua);
    var iosDigerTarayici = iOS && /CriOS|FxiOS|EdgiOS|OPiOS|YaBrowser/.test(ua);
    var iosSafari = iOS && !iosDigerTarayici && !uygulamaIci && /Safari/.test(ua);
    var macSafari = !iOS && /Macintosh/.test(ua) && /Safari/.test(ua) && !/Chrome|Chromium|Edg\//.test(ua);
    var firefoxMasaustu = !iOS && /Firefox/.test(ua) && !/Android/.test(ua);
    var android = /Android/.test(ua);
    var samsung = /SamsungBrowser/.test(ua);

    function kuruluMu() {
        try {
            return window.matchMedia('(display-mode: standalone)').matches
                || window.matchMedia('(display-mode: minimal-ui)').matches
                || navigator.standalone === true;
        } catch (e) { return navigator.standalone === true; }
    }

    var istem = null; // beforeinstallprompt olayı

    function dugmeler() { return document.querySelectorAll('[data-uygulama-kur]'); }
    function dugmeleriGoster(acik) {
        dugmeler().forEach(function (b) { if (acik) b.removeAttribute('hidden'); else b.setAttribute('hidden', ''); });
    }

    function sakla(k, v) { try { localStorage.setItem(k, v); } catch (e) { } }
    function oku(k) { try { return localStorage.getItem(k); } catch (e) { return null; } }

    // ── İkonlar ──────────────────────────────────────────────────
    var ikon = {
        paylas: '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 15V3"/><path d="m8 7 4-4 4 4"/><path d="M8 11H6a2 2 0 0 0-2 2v6a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-6a2 2 0 0 0-2-2h-2"/></svg>',
        ekle: '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="4"/><path d="M12 8v8M8 12h8"/></svg>',
        nokta: '<svg viewBox="0 0 24 24" width="20" height="20" fill="currentColor" aria-hidden="true"><circle cx="5" cy="12" r="1.8"/><circle cx="12" cy="12" r="1.8"/><circle cx="19" cy="12" r="1.8"/></svg>',
        dikey: '<svg viewBox="0 0 24 24" width="20" height="20" fill="currentColor" aria-hidden="true"><circle cx="12" cy="5" r="1.8"/><circle cx="12" cy="12" r="1.8"/><circle cx="12" cy="19" r="1.8"/></svg>',
        tamam: '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12 5 5L20 7"/></svg>',
        kapat: '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="m6 6 12 12M6 18 18 6"/></svg>',
        indir: '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M5 21h14"/></svg>'
    };

    // ── Stil (sayfadan bağımsız) ─────────────────────────────────
    function stilEkle() {
        if (document.getElementById('uk-stil')) return;
        var css = '[data-uygulama-kur][hidden]{display:none!important}' +
            '.uk-dialog{border:0;padding:0;border-radius:16px;width:min(440px,calc(100vw - 24px));max-height:calc(100vh - 24px);background:#fff;color:#16242c;box-shadow:0 24px 64px rgba(16,32,48,.3);font-family:inherit}' +
            '.uk-dialog::backdrop{background:rgba(16,24,32,.5)}' +
            '.uk-bas{display:flex;align-items:center;gap:12px;padding:18px 18px 8px}' +
            '.uk-logo{width:48px;height:48px;border-radius:12px;flex:none;box-shadow:0 2px 8px rgba(0,0,0,.12)}' +
            '.uk-bas h2{font-size:1.05rem;font-weight:700;margin:0;line-height:1.3}' +
            '.uk-bas p{margin:2px 0 0;font-size:.82rem;color:#5b6b75}' +
            '.uk-x{margin-left:auto;align-self:flex-start;border:0;background:transparent;color:#5b6b75;padding:6px;border-radius:8px;cursor:pointer}' +
            '.uk-x:hover{background:#eef2f4}' +
            '.uk-ic{padding:8px 18px 18px}' +
            '.uk-adim{list-style:none;margin:8px 0 0;padding:0;counter-reset:uk}' +
            '.uk-adim li{counter-increment:uk;display:flex;gap:12px;align-items:flex-start;padding:10px 0;border-top:1px solid #edf1f3;font-size:.92rem;line-height:1.45}' +
            '.uk-adim li:first-child{border-top:0}' +
            '.uk-adim li::before{content:counter(uk);flex:none;width:26px;height:26px;border-radius:50%;background:#e3f2f0;color:#0b6e66;font-weight:700;font-size:.82rem;display:grid;place-items:center}' +
            '.uk-rozet{display:inline-flex;align-items:center;gap:4px;vertical-align:middle;padding:2px 8px;border-radius:8px;background:#f1f4f6;border:1px solid #dfe6ea;color:#0a6efd;font-weight:600;font-size:.85rem;white-space:nowrap}' +
            '.uk-rozet svg{width:16px;height:16px}' +
            '.uk-not{margin:12px 0 0;padding:10px 12px;border-radius:10px;background:#fff7e6;color:#7a5200;font-size:.82rem;line-height:1.45}' +
            '.uk-bilgi{margin:12px 0 0;padding:10px 12px;border-radius:10px;background:#eef6f5;color:#0b5c55;font-size:.82rem;line-height:1.45}' +
            '.uk-alt{display:flex;gap:8px;justify-content:flex-end;flex-wrap:wrap;padding:0 18px 18px}' +
            '.uk-btn{display:inline-flex;align-items:center;gap:6px;border:1px solid #d5dee3;background:#fff;color:#16242c;border-radius:10px;padding:9px 14px;font-weight:600;font-size:.88rem;cursor:pointer}' +
            '.uk-btn-ana{background:#0b6e66;border-color:#0b6e66;color:#fff}' +
            '.uk-ok{position:fixed;z-index:1;pointer-events:none;color:#0b6e66;animation:uk-zipla 1.2s ease-in-out infinite}' +
            '@keyframes uk-zipla{0%,100%{transform:translateY(0)}50%{transform:translateY(8px)}}' +
            '.uk-serit{position:fixed;left:12px;right:12px;bottom:calc(12px + env(safe-area-inset-bottom));z-index:1050;display:flex;align-items:center;gap:10px;padding:10px 10px 10px 12px;border-radius:14px;background:#102f3d;color:#fff;box-shadow:0 12px 32px rgba(0,0,0,.25);font-size:.88rem;line-height:1.35}' +
            '.uk-serit img{width:36px;height:36px;border-radius:9px;flex:none}' +
            '.uk-serit b{display:block}' +
            '.uk-serit .uk-btn{padding:7px 12px;background:#fff;color:#102f3d;border-color:#fff;margin-left:auto;flex:none}' +
            '.uk-serit .uk-x{color:#cfe0e6;align-self:center;margin-left:0}' +
            '.uk-serit .uk-x:hover{background:rgba(255,255,255,.1)}' +
            '[data-tema="dark"] .uk-dialog{background:#1b2730;color:#e6edf1}' +
            '[data-tema="dark"] .uk-adim li{border-color:#2a3a45}' +
            '[data-tema="dark"] .uk-rozet{background:#24343f;border-color:#33454f;color:#7fb4ff}' +
            '[data-tema="dark"] .uk-btn{background:#24343f;border-color:#33454f;color:#e6edf1}' +
            '[data-tema="dark"] .uk-btn-ana{background:#11968b;border-color:#11968b;color:#fff}' +
            '[data-tema="dark"] .uk-bas p,[data-tema="dark"] .uk-x{color:#9fb1bb}';
        var s = document.createElement('style');
        s.id = 'uk-stil';
        s.textContent = css;
        document.head.appendChild(s);
    }

    function r(etiket, ic) { return '<span class="uk-rozet">' + (ic || '') + etiket + '</span>'; }

    // ── Platforma göre anlatım ───────────────────────────────────
    function icerik() {
        var ipad = /iPad/.test(ua) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);

        if (uygulamaIci) {
            return {
                alt: 'Bu sayfa bir uygulamanın içinde (WhatsApp, Instagram…) açıldı.',
                adimlar: [
                    'Sağ üstteki ' + r('', ikon.nokta) + ' ya da ' + r('', ikon.paylas) + ' düğmesine dokunun.',
                    iOS ? r('Safari\'de Aç') + ' seçeneğini seçin.' : r('Tarayıcıda aç') + ' seçeneğini seçin.',
                    'Açılan sayfada tekrar <b>Uygulamayı indir</b>\'e dokunun.'
                ],
                not: 'Uygulama içi tarayıcılar ana ekrana ekleme yapamaz. Bağlantıyı kopyalayıp ' + (iOS ? 'Safari' : 'Chrome') + '\'ye de yapıştırabilirsiniz.',
                kopyala: true
            };
        }
        if (iosSafari) {
            return {
                alt: (ipad ? 'iPad' : 'iPhone') + ' için 3 adım, 10 saniye.',
                adimlar: [
                    (ipad ? 'Sağ üstteki' : 'Alttaki') + ' ' + r('Paylaş', ikon.paylas) + ' düğmesine dokunun. Görmüyorsanız önce ' + r('', ikon.nokta) + ' düğmesine dokunun.',
                    'Listeyi aşağı kaydırıp ' + r('Ana Ekrana Ekle', ikon.ekle) + ' seçeneğine dokunun.',
                    '"Web Uygulaması olarak aç" açıksa açık bırakın, sağ üstte ' + r('Ekle') + '\'ye dokunun.'
                ],
                bilgi: 'Özem simgesi ana ekranınıza gelir ve tam ekran uygulama gibi açılır. İlk açılışta bir kez giriş yapmanız istenir (iPhone, ana ekran uygulamasını Safari\'den ayrı tutar).',
                ok: !ipad
            };
        }
        if (iosDigerTarayici) {
            var chrome = /CriOS/.test(ua), edge = /EdgiOS/.test(ua);
            return {
                alt: 'iPhone / iPad',
                adimlar: [
                    (chrome ? 'Adres çubuğunun sağındaki ' : edge ? 'Alttaki menüde ' : 'Menüdeki ') + r('Paylaş', ikon.paylas) + ' düğmesine dokunun.',
                    r('Ana Ekrana Ekle', ikon.ekle) + ' seçeneğini seçin (listede yoksa aşağı kaydırın ya da "Daha Fazla"ya dokunun).',
                    'Sağ üstte ' + r('Ekle') + '\'ye dokunun.'
                ],
                not: 'Seçenek çıkmıyorsa iOS sürümünüz eski olabilir: bağlantıyı kopyalayıp <b>Safari</b>\'de açın ve oradan ekleyin.',
                kopyala: true
            };
        }
        if (macSafari) {
            return {
                alt: 'Mac (Safari)',
                adimlar: [
                    'Üst menüden ' + r('Dosya') + ' menüsünü açın.',
                    r('Dock\'a Ekle…') + ' seçeneğine tıklayın.',
                    r('Ekle') + '\'ye tıklayın; Özem Dock\'ta ve Launchpad\'de görünür.'
                ],
                not: 'Bu seçenek macOS Sonoma (14) ve sonrasında vardır.'
            };
        }
        if (firefoxMasaustu) {
            return {
                alt: 'Firefox',
                adimlar: [
                    'Firefox masaüstünde uygulama yüklemeyi desteklemiyor.',
                    'Bu adresi <b>Chrome</b> ya da <b>Edge</b>\'de açın.',
                    'Adres çubuğunun sağındaki ' + r('Yükle', ikon.indir) + ' simgesine tıklayın.'
                ],
                kopyala: true
            };
        }
        if (samsung) {
            return {
                alt: 'Samsung İnternet',
                adimlar: [
                    'Alttaki ' + r('Menü') + ' (≡) düğmesine dokunun.',
                    r('Sayfayı ekle') + ' → ' + r('Ana ekran') + ' seçin.',
                    r('Ekle') + '\'ye dokunun.'
                ]
            };
        }
        if (android) {
            return {
                alt: 'Android',
                adimlar: [
                    'Sağ üstteki ' + r('', ikon.dikey) + ' menüsüne dokunun.',
                    r('Uygulamayı yükle') + ' ya da ' + r('Ana ekrana ekle') + ' seçin.',
                    r('Yükle') + '\'ye dokunun.'
                ],
                not: 'Menüde "Uygulamayı aç" yazıyorsa Özem zaten yüklü; ana ekrandan açabilirsiniz.'
            };
        }
        // Masaüstü Chrome / Edge (pencere hazır değilse)
        return {
            alt: 'Bilgisayar (Chrome / Edge)',
            adimlar: [
                'Adres çubuğunun sağındaki ' + r('Yükle', ikon.indir) + ' simgesine tıklayın.',
                'Simge yoksa: Chrome\'da ' + r('', ikon.dikey) + ' → <b>Yayınla, kaydet ve paylaş</b> → <b>Sayfayı uygulama olarak yükle</b>; Edge\'de ' + r('', ikon.nokta) + ' → <b>Uygulamalar</b> → <b>Bu siteyi uygulama olarak yükle</b>.',
                r('Yükle') + '\'ye tıklayın; Özem masaüstünde ve başlat menüsünde görünür.'
            ],
            not: 'Menüde "Özem uygulamasını aç" yazıyorsa zaten yüklü.'
        };
    }

    // ── Pencere ──────────────────────────────────────────────────
    var dlg = null;
    function pencereAc() {
        stilEkle();
        var c = icerik();
        if (!dlg) {
            dlg = document.createElement('dialog');
            dlg.className = 'uk-dialog';
            dlg.setAttribute('aria-labelledby', 'uk-baslik');
            document.body.appendChild(dlg);
            dlg.addEventListener('click', function (e) { if (e.target === dlg) kapat(); });
            dlg.addEventListener('close', function () { var o = document.querySelector('.uk-ok'); if (o) o.remove(); });
        }
        dlg.innerHTML =
            '<div class="uk-bas">' +
            '<img class="uk-logo" src="/icons/apple-touch-icon.png" alt="" onerror="this.src=\'/icons/icon-192x192.png\'">' +
            '<div><h2 id="uk-baslik">' + ((iOS || android || uygulamaIci) ? 'Özem\'i ana ekranınıza ekleyin' : 'Özem\'i bilgisayarınıza yükleyin') + '</h2><p>' + c.alt + '</p></div>' +
            '<button type="button" class="uk-x" data-uk-kapat aria-label="Kapat">' + ikon.kapat + '</button>' +
            '</div>' +
            '<div class="uk-ic"><ol class="uk-adim">' + c.adimlar.map(function (a) { return '<li><span>' + a + '</span></li>'; }).join('') + '</ol>' +
            (c.bilgi ? '<div class="uk-bilgi">' + c.bilgi + '</div>' : '') +
            (c.not ? '<div class="uk-not">' + c.not + '</div>' : '') +
            '</div>' +
            '<div class="uk-alt">' +
            (c.kopyala ? '<button type="button" class="uk-btn" data-uk-kopyala>Bağlantıyı kopyala</button>' : '') +
            '<button type="button" class="uk-btn uk-btn-ana" data-uk-kapat>' + ikon.tamam + ' Anladım</button>' +
            '</div>';

        dlg.querySelectorAll('[data-uk-kapat]').forEach(function (b) { b.addEventListener('click', kapat); });
        var kb = dlg.querySelector('[data-uk-kopyala]');
        if (kb) kb.addEventListener('click', function () {
            var url = location.origin + '/';
            var bitti = function () { kb.textContent = 'Kopyalandı ✓'; };
            if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(url).then(bitti, function () { prompt('Bağlantı:', url); });
            else prompt('Bağlantı:', url);
        });

        if (typeof dlg.showModal === 'function') dlg.showModal(); else dlg.setAttribute('open', '');

        // iPhone Safari: Paylaş düğmesinin olduğu alt kısmı gösteren ok
        if (c.ok) {
            var ok = document.createElement('div');
            ok.className = 'uk-ok';
            ok.style.left = 'calc(50% - 14px)';
            ok.style.bottom = 'calc(6px + env(safe-area-inset-bottom))';
            ok.innerHTML = '<svg viewBox="0 0 24 24" width="28" height="28" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round"><path d="M12 4v15"/><path d="m6 13 6 6 6-6"/></svg>';
            document.body.appendChild(ok);
        }
    }
    function kapat() {
        if (!dlg) return;
        if (typeof dlg.close === 'function') dlg.close(); else dlg.removeAttribute('open');
        var o = document.querySelector('.uk-ok'); if (o) o.remove();
    }

    // ── Düğmeye tıklama ──────────────────────────────────────────
    function kur(e) {
        if (e) e.preventDefault();
        seritKapat(true);
        if (istem) {
            var p = istem;
            istem = null;
            p.prompt();
            if (p.userChoice) p.userChoice.then(function (s) { if (s && s.outcome === 'accepted') dugmeleriGoster(false); });
            return;
        }
        pencereAc();
    }

    // ── iPhone hatırlatma şeridi (bir kez; kapatılırsa 30 gün çıkmaz) ──
    var serit = null;
    function seritGoster() {
        if (!iOS || kuruluMu()) return;
        var son = parseInt(oku('uk-serit-kapali') || '0', 10);
        if (son && Date.now() - son < 30 * 864e5) return;
        if (!document.querySelector('[data-uygulama-kur]')) return; // düğmesi olmayan sayfalarda şerit yok
        if (/^\/account\//i.test(location.pathname)) return; // giriş ekranında şerit formu kapatmasın
        stilEkle();
        serit = document.createElement('div');
        serit.className = 'uk-serit';
        serit.setAttribute('role', 'region');
        serit.setAttribute('aria-label', 'Uygulamayı indir');
        serit.innerHTML = '<img src="/icons/apple-touch-icon.png" alt="" onerror="this.src=\'/icons/icon-192x192.png\'">' +
            '<div><b>Özem\'i ana ekranınıza ekleyin</b>Tek dokunuşla, tam ekran açılır.</div>' +
            '<button type="button" class="uk-btn" data-uk-serit-kur>Nasıl?</button>' +
            '<button type="button" class="uk-x" aria-label="Kapat" data-uk-serit-kapat>' + ikon.kapat + '</button>';
        document.body.appendChild(serit);
        serit.querySelector('[data-uk-serit-kur]').addEventListener('click', kur);
        serit.querySelector('[data-uk-serit-kapat]').addEventListener('click', function () { seritKapat(true); });
    }
    function seritKapat(kalici) {
        if (kalici) sakla('uk-serit-kapali', String(Date.now()));
        if (serit) { serit.remove(); serit = null; }
    }

    // ── Başlat ───────────────────────────────────────────────────
    window.addEventListener('beforeinstallprompt', function (e) {
        e.preventDefault();
        istem = e;
        if (!kuruluMu()) dugmeleriGoster(true);
    });
    window.addEventListener('appinstalled', function () {
        istem = null;
        dugmeleriGoster(false);
        seritKapat(true);
    });

    function baslat() {
        stilEkle();
        if (kuruluMu()) { dugmeleriGoster(false); return; }
        dugmeler().forEach(function (b) {
            b.removeAttribute('hidden');
            b.addEventListener('click', kur);
        });
        setTimeout(seritGoster, 1500);
    }
    if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', baslat); else baslat();

    window.ozemUygulamaKur = kur;
})();
