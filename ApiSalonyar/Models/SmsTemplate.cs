using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiSalonyar.Models
{
    [Table("SmsTemplate", Schema = "Notifications")]
    public partial class SmsTemplate
    {
        public SmsTemplate()
        {
            SmsQueues = new HashSet<SmsQueue>();
        }

        public int      SmsTemplateId    { get; set; }
        public int      BranchId         { get; set; }
        public int?     TreatmentId      { get; set; }
        public string   Title            { get; set; } = null!;
        public string   Body             { get; set; } = null!;
        public string   TriggerType      { get; set; } = null!;
        public int      SendDelayMinutes { get; set; }
        public bool     IsActive         { get; set; }
        public string   SmsType          { get; set; } = null!;
        public bool     IsDefaultChecked { get; set; }   // تیک پیش‌فرض در صفحه رزرو (فقط برای AFTER_RESERVATION)
        public DateTime CreatedAt        { get; set; }
        public bool     IsDeleted        { get; set; }

        public virtual Branch?     Branch    { get; set; }
        public virtual Treatment?  Treatment { get; set; }
        public virtual ICollection<SmsQueue>? SmsQueues { get; set; }
    }
}
