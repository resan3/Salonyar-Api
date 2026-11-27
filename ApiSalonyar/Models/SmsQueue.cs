using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;

namespace ApiSalonyar.Models
{
    [Table("SmsQueue", Schema = "Notifications")]
    public partial class SmsQueue
    {
        public int       SmsQueueId    { get; set; }
        public int       BranchId      { get; set; }
        public int?      PatientId     { get; set; }
        public int?      ReservationId { get; set; }
        public int?      TemplateId    { get; set; }
        public string    Mobile        { get; set; } = null!;
        public string    Body          { get; set; } = null!;
        public DateTime  ScheduledAt   { get; set; }
        public string    Status        { get; set; } = null!;
        public int       RetryCount    { get; set; }
        public DateTime? LastAttemptAt { get; set; }
        public string?   ErrorMessage  { get; set; }
        public DateTime  CreatedAt     { get; set; }

        public virtual Branch?          Branch      { get; set; }
        public virtual Patient?         Patient     { get; set; }
        public virtual RoomReservation? Reservation { get; set; }
        public virtual SmsTemplate?     Template    { get; set; }
    }
}
