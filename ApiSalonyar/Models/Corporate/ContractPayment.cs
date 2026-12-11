using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class ContractPayment
    {
        public int ContractPaymentId { get; set; }
        public int ContractId { get; set; }
        public int PaymentMethodId { get; set; }
        public decimal Amount { get; set; }
        public DateTime PaidAt { get; set; }
        public string? ConfirmationCode { get; set; }
        public string? Notes { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public int? CreatedByUserId { get; set; }

        public virtual Contract? Contract { get; set; }
        public virtual PaymentMethod? PaymentMethod { get; set; }
        public virtual User? CreatedByUser { get; set; }
    }
}