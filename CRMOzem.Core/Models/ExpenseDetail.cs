using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CRMOzem.Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRMOzem.Core.Models
{
    public class ExpenseDetail
    {
        public int Id { get; set; }
        public int ReportId { get; set; }
        public DateTime Date { get; set; }
        /// <summary>Görünen kategori adı ("Yemek › Öğle yemeği"). Eski kayıtlarda serbest metin.</summary>
        public string Category { get; set; }
        /// <summary>Seçilen masraf kategorisi (alt kategori ya da alt kategorisi olmayan ana kategori).</summary>
        public int? KategoriId { get; set; }
        public virtual MasrafKategori? Kategori { get; set; }
        /// <summary>Sınıflandırmadan önceki serbest metin kategori (iz için saklanır).</summary>
        [System.ComponentModel.DataAnnotations.MaxLength(128)]
        public string? EskiKategori { get; set; }
        public string Description { get; set; }
        [Precision(18, 2)]
        public decimal Amount { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
        public virtual ExpenseReport Report { get; set; }
        public int? OverrideCycleMonth { get; set; }
        public int? OverrideCycleYear { get; set; }

    }
}
