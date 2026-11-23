using CRMOzem.Core.Models;
using CRMOzem.DataAccess.Context;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace CRMOzem.Web.Areas.Admin
{
    /// <summary>
    /// Bir kullanıcıyı ona bağlı kayıtlarla birlikte siler.
    ///
    /// Hangi tabloların kullanıcıya bağlı olduğu EF modelinden okunur (elle
    /// liste tutulmaz; yeni bir tablo kullanıcıya bağlanırsa kendiliğinden
    /// kapsanır):
    ///   · Zorunlu bağlantı (masraf raporu, izin talebi, izin bakiyesi, eğitim
    ///     katılımı…) → kayıt SİLİNİR, onun alt kayıtları da (masraf kalemleri…).
    ///   · İsteğe bağlı bağlantı (ör. zimmet kişisi) → kayıt KALIR, yalnızca
    ///     kullanıcı bağlantısı boşaltılır (zimmet geçmişi ad-soyadla durur).
    /// Hepsi tek işlemde (transaction) yapılır: bir adım hata verirse hiçbir
    /// şey silinmez.
    /// </summary>
    public static class KullaniciSilici
    {
        private const int AzamiDerinlik = 6;

        private static readonly Dictionary<string, string> Adlar = new()
        {
            ["ExpenseReport"] = "masraf raporu",
            ["ExpenseDetail"] = "masraf kalemi",
            ["LeaveRequest"] = "izin talebi",
            ["UserLeaveBalance"] = "izin bakiyesi kaydı",
            ["UserSupervisor"] = "yönetici bağlantısı",
            ["TrainingParticipation"] = "eğitim katılımı",
            ["TrainingVisibleUser"] = "eğitim görünürlüğü",
            ["TrainingAnswer"] = "eğitim cevabı",
            ["TrainingResult"] = "eğitim sonucu",
            ["Assignee"] = "zimmet kişisi (kayıt kalır, bağlantı kalkar)",
        };

        /// <summary>Silinirse etkilenecek kayıtlar: "12 masraf raporu" gibi.</summary>
        public static async Task<List<string>> OzetAsync(ApplicationDbContext db, string userId)
        {
            var sonuc = new List<string>();
            var kullanici = db.Model.FindEntityType(typeof(ApplicationUser))!;

            foreach (var fk in Bagimlilar(db, kullanici))
            {
                var t = Tablo(db, fk.DeclaringEntityType);
                var c = Kolon(fk.DeclaringEntityType, fk.Properties[0]);
                var n = await db.Database
                    .SqlQueryRaw<int>($"SELECT COUNT(*) AS [Value] FROM {t} WHERE [{c}] = {{0}}", userId)
                    .SingleAsync();
                if (n == 0) continue;

                var ad = Adlar.TryGetValue(fk.DeclaringEntityType.ClrType.Name, out var a) ? a : fk.DeclaringEntityType.ClrType.Name;
                sonuc.Add($"{n} {ad}");
            }
            return sonuc;
        }

        public static async Task<IdentityResult> SilAsync(
            ApplicationDbContext db, UserManager<ApplicationUser> userManager, ApplicationUser user)
        {
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync();

                var kullanici = db.Model.FindEntityType(typeof(ApplicationUser))!;
                await BagimlilariIsleAsync(db, kullanici, a => $"{a}.[{Kolon(kullanici, kullanici.FindPrimaryKey()!.Properties[0])}] = {{0}}", user.Id, 0);

                var sonuc = await userManager.DeleteAsync(user);   // roller, oturum kayıtları vb. Identity siler
                if (sonuc.Succeeded) await tx.CommitAsync();
                else await tx.RollbackAsync();
                return sonuc;
            });
        }

        // ── İç işler ─────────────────────────────────────────────

        /// <summary>Kullanıcıya (ya da başka bir tabloya) bağlı, Identity dışındaki tablolar.</summary>
        private static IEnumerable<IForeignKey> Bagimlilar(ApplicationDbContext db, IEntityType principal) =>
            db.Model.GetEntityTypes()
                .Where(e => !e.IsOwned() && e.GetTableName() != null)
                .Where(e => e.ClrType.Namespace?.StartsWith("Microsoft.AspNetCore.Identity") != true)
                .SelectMany(e => e.GetDeclaredForeignKeys())
                .Where(fk => fk.PrincipalEntityType == principal && fk.Properties.Count == 1);

        /// <param name="kosul">Verilen takma ada göre bu tablodaki silinecek satırları seçen SQL koşulu.</param>
        private static async Task BagimlilariIsleAsync(
            ApplicationDbContext db, IEntityType tablo, Func<string, string> kosul, string userId, int derinlik)
        {
            if (derinlik > AzamiDerinlik) return;
            var sqlite = db.Database.ProviderName?.Contains("Sqlite") == true;
            var ust = "u" + derinlik;

            foreach (var fk in Bagimlilar(db, tablo).ToList())
            {
                var dep = fk.DeclaringEntityType;
                if (dep == tablo) continue;   // kendine bağlı tablolar
                var depTablo = Tablo(db, dep);
                var depKolon = Kolon(dep, fk.Properties[0]);
                var hedefKolon = Kolon(tablo, fk.PrincipalKey.Properties[0]);

                // Bu bağımlı satır, silinecek bir üst satıra bağlı mı?
                Func<string, string> depKosul = d =>
                    $"EXISTS (SELECT 1 FROM {Tablo(db, tablo)} {ust} WHERE {ust}.[{hedefKolon}] = {d}.[{depKolon}] AND ({kosul(ust)}))";

                if (fk.IsRequired)
                {
                    // Önce torunlar, sonra kendisi
                    await BagimlilariIsleAsync(db, dep, depKosul, userId, derinlik + 1);
                    var sql = sqlite
                        ? $"DELETE FROM {depTablo} AS d WHERE {depKosul("d")}"
                        : $"DELETE d FROM {depTablo} d WHERE {depKosul("d")}";
                    await db.Database.ExecuteSqlRawAsync(sql, userId);
                }
                else
                {
                    var sql = sqlite
                        ? $"UPDATE {depTablo} AS d SET [{depKolon}] = NULL WHERE {depKosul("d")}"
                        : $"UPDATE d SET d.[{depKolon}] = NULL FROM {depTablo} d WHERE {depKosul("d")}";
                    await db.Database.ExecuteSqlRawAsync(sql, userId);
                }
            }
        }

        private static string Tablo(ApplicationDbContext db, IEntityType e)
        {
            var sqlite = db.Database.ProviderName?.Contains("Sqlite") == true;
            var schema = e.GetSchema();
            return sqlite || string.IsNullOrEmpty(schema) ? $"[{e.GetTableName()}]" : $"[{schema}].[{e.GetTableName()}]";
        }

        private static string Kolon(IEntityType e, IProperty p) =>
            p.GetColumnName(StoreObjectIdentifier.Table(e.GetTableName()!, e.GetSchema())) ?? p.Name;
    }
}
