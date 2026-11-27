using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiSalonyar.Models
{
    [Table("SmsLog", Schema = "Notifications")]
    public partial class SmsLog
    {
        public int       SmsLogId         { get; set; }
        public int?      QueueId          { get; set; }
        public int       BranchId         { get; set; }
        public int?      PatientId        { get; set; }
        public int?      ReservationId    { get; set; }
        public string    Mobile           { get; set; } = null!;
        public string    Body             { get; set; } = null!;
        public DateTime  SentAt           { get; set; }
        public string    Status           { get; set; } = null!;
        public string?   ProviderResponse { get; set; }
        public string?   ErrorMessage     { get; set; }
        public string    SmsType          { get; set; } = null!;
        public int?      CreatedByUserId  { get; set; }
        public DateTime  CreatedAt        { get; set; }

        public virtual Branch?          Branch      { get; set; }
        public virtual Patient?         Patient     { get; set; }
        public virtual RoomReservation? Reservation { get; set; }
        public virtual SmsQueue?        Queue       { get; set; }
        public virtual User?            CreatedByUser { get; set; }
    }
}
