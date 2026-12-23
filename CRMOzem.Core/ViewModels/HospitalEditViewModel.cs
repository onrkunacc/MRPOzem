using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CRMOzem.Core.ViewModels
{
    public class HospitalEditViewModel
    {
        public int HospitalID { get; set; }

        [Required(ErrorMessage = "Hastane adı zorunludur.")]
        [StringLength(150)]
        public string HospitalName { get; set; }

        public bool Aktif { get; set; } = true;

        [StringLength(500)]
        public string? Address { get; set; }

        [StringLength(50)]
        public string? Phone { get; set; }

        [DataType(DataType.Date)]
        public DateTime? IhaleTarihi { get; set; }

        [StringLength(100)]
        public string? IhaleNumarasi { get; set; }
    }
}
