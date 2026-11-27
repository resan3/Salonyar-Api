
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace ApiSalonyar.Models
{

    [Table("PaymentMethodCommissionHistory", Schema = "Accounting")]

    public class PaymentMethodCommissionHistory
    {
        [Key]
        public int HistoryId { get; set; }
        public int PaymentMethodId { get; set; }
        public decimal CommissionRate { get; set; }
        public DateTime EffectiveFrom { get; set; }
        public DateTime? EffectiveTo { get; set; }
        public string? Notes { get; set; }
    }
}
