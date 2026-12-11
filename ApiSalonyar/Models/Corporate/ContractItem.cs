using System;
using ApiSalonyar.Models;

namespace ApiSalonyar.Models.Corporate
{
    public class ContractItem
    {
        public int ContractItemId { get; set; }
        public int ContractId { get; set; }
        public string ItemType { get; set; } = null!;   // SERVICE | AMOUNT
        public string? Title { get; set; }

        // نوع SERVICE
        public int? TreatmentId { get; set; }
        public int? Quantity { get; set; }
        public decimal? UnitPrice { get; set; }
        public int AllocatedQuantity { get; set; }

        // نوع AMOUNT
        public decimal? CreditAmount { get; set; }
        public decimal AllocatedAmount { get; set; }

        // برای نوع AMOUNT: تعداد نفر × مبلغ هر نفر
        public int? PersonCount { get; set; }
        public decimal? AmountPerPerson { get; set; }


        public decimal TotalPrice { get; set; }
        public byte[] RowVersion { get; set; } = null!;

        public virtual Contract? Contract { get; set; }
        public virtual Treatment? Treatment { get; set; }
    }
}