using CRMOzem.Core.Models;
using CRMOzem.Core.ViewModels;
using CRMOzem.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CRMOzem.Business.Helpers
{
    /// <summary>
    /// Masraf kategorisi okuma yardımcıları. Controller'lar DI değişikliği olmadan
    /// doğrudan ApplicationDbContext ile kullanabilsin diye statik.
    /// </summary>
    public static class MasrafKategoriDeposu
    {
        /// <summary>Tablo boşsa standart kategori ağacını yükler.</summary>
        public static async Task StandartYukleAsync(ApplicationDbContext db, CancellationToken ct = default)
        {
            if (await db.MasrafKategorileri.AnyAsync(ct)) return;
            var sira = 0;
            foreach (var (ad, altlar, ipucu) in MasrafKategoriAdlari.Standart)
            {
                var ana = new MasrafKategori { Ad = ad, Sira = ++sira, Aktif = true, Aciklama = ipucu };
                var altSira = 0;
                foreach (var alt in altlar)
                    ana.AltKategoriler.Add(new MasrafKategori { Ad = alt, Sira = ++altSira, Aktif = true });
                db.MasrafKategorileri.Add(ana);
            }
            await db.SaveChangesAsync(ct);
        }

        /// <summary>Girişte seçilebilen aktif kategoriler, ekran sırasıyla.</summary>
        public static async Task<List<MkSecenekVm>> SeceneklerAsync(ApplicationDbContext db, CancellationToken ct = default)
        {
            await StandartYukleAsync(db, ct);
            var tumu = await db.MasrafKategorileri.AsNoTracking()
                .Select(k => new { k.Id, k.Ad, k.UstKategoriId, k.Sira, k.Aktif, k.Aciklama })
                .ToListAsync(ct);
            var liste = new List<MkSecenekVm>();
            foreach (var ana in tumu.Where(k => k.UstKategoriId == null && k.Aktif).OrderBy(k => k.Sira).ThenBy(k => k.Ad))
            {
                var altlar = tumu.Where(k => k.UstKategoriId == ana.Id && k.Aktif).OrderBy(k => k.Sira).ThenBy(k => k.Ad).ToList();
                if (altlar.Count == 0)
                    liste.Add(new MkSecenekVm { Id = ana.Id, Ad = ana.Ad, TamAd = ana.Ad, Aciklama = ana.Aciklama });
                else
                    liste.AddRange(altlar.Select(a => new MkSecenekVm
                    {
                        Id = a.Id, Ad = a.Ad, TamAd = ana.Ad + " › " + a.Ad, UstAd = ana.Ad, UstId = ana.Id,
                        Aciklama = a.Aciklama ?? ana.Aciklama
                    }));
            }
            return liste;
        }

        /// <summary>
        /// Masrafa yazılabilecek kategoriyi doğrular: aktif olmalı ve alt kategorisi olan bir ana kategori olmamalı.
        /// Geçerliyse (Id, TamAd), değilse null.
        /// </summary>
        public static async Task<(int Id, string TamAd)?> CozAsync(ApplicationDbContext db, int? kategoriId, CancellationToken ct = default)
        {
            if (kategoriId is not > 0) return null;
            var k = await db.MasrafKategorileri.AsNoTracking()
                .Where(x => x.Id == kategoriId.Value && x.Aktif)
                .Select(x => new
                {
                    x.Id, x.Ad,
                    UstAd = x.UstKategori != null ? x.UstKategori.Ad : null,
                    UstAktif = x.UstKategori == null || x.UstKategori.Aktif,
                    AltVar = x.AltKategoriler.Any(a => a.Aktif)
                })
                .FirstOrDefaultAsync(ct);
            if (k == null || k.AltVar || !k.UstAktif) return null;
            return (k.Id, k.UstAd != null ? k.UstAd + " › " + k.Ad : k.Ad);
        }

        /// <summary>Eski serbest metni (ör. "Otopark") bir kategori adına birebir uyuyorsa onu bulur.</summary>
        public static async Task<(int Id, string TamAd)?> MetindenBulAsync(ApplicationDbContext db, string? metin, CancellationToken ct = default)
        {
            var m = MasrafSiniflandirici.Sadelestir(metin);
            if (m.Length == 0) return null;
            foreach (var s in await SeceneklerAsync(db, ct))
                if (MasrafSiniflandirici.Sadelestir(s.TamAd) == m || MasrafSiniflandirici.Sadelestir(s.Ad) == m)
                    return (s.Id, s.TamAd);
            return null;
        }
    }
}
