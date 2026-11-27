using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiSalonyar.Models
{
    [Table("SmsSettings", Schema = "Notifications")]
    public partial class SmsSettings
    {
        public int     SmsSettingsId          { get; set; }
        public int     BranchId               { get; set; }
        public string? Username               { get; set; }
        public string? Password               { get; set; }
        public string? SenderNumber           { get; set; }
        public bool    IsEnabled              { get; set; }
        public bool    EnableAfterReservation { get; set; }
        public bool    EnableReminder         { get; set; }
        public int     ReminderHoursBefore    { get; set; }
        public DateTime? UpdatedAt            { get; set; }
        public int?    UpdatedByUserId        { get; set; }

        public virtual Branch? Branch { get; set; }
        public virtual User?   UpdatedByUser { get; set; }
    }
}
