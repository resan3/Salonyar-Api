using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace ApiSalonyar.Models.Corporate
{
    public static class CorporateModelConfiguration
    {
        public static void ApplyCorporateModel(this ModelBuilder mb)
        {
            mb.Entity<Company>(e =>
            {
                e.ToTable("Company", "Corporate");
                e.HasKey(x => x.CompanyId);
                e.Property(x => x.Name).HasMaxLength(200);
                e.Property(x => x.Phone).HasMaxLength(20);
                e.Property(x => x.Address).HasMaxLength(500);
                e.Property(x => x.ContactPersonName).HasMaxLength(150);
                e.Property(x => x.ContactPersonMobile).HasMaxLength(20);
                e.Property(x => x.Notes).HasMaxLength(1000);
                e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<Contract>(e =>
            {
                e.ToTable("Contract", "Corporate");
                e.HasKey(x => x.ContractId);
                e.Property(x => x.ContractNumber).HasMaxLength(30);
                e.HasIndex(x => x.ContractNumber).IsUnique();
                e.Property(x => x.Title).HasMaxLength(200);
                e.Property(x => x.Notes).HasMaxLength(1000);
                e.Property(x => x.Status).HasMaxLength(15).IsUnicode(false);
                e.Property(x => x.StartDate).HasColumnType("date");
                e.Property(x => x.EndDate).HasColumnType("date");
                e.Property(x => x.DiscountPercent).HasPrecision(5, 2);
                e.Property(x => x.RowVersion).IsRowVersion();
                e.HasOne(x => x.Company).WithMany(c => c.Contracts).HasForeignKey(x => x.CompanyId);
                e.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<ContractItem>(e =>
            {
                e.ToTable("ContractItem", "Corporate");
                e.HasKey(x => x.ContractItemId);
                e.Property(x => x.ItemType).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.Title).HasMaxLength(200);
                e.Property(x => x.RowVersion).IsRowVersion();
                e.Property(x => x.AmountPerPerson).HasPrecision(18, 2);

                e.HasIndex(x => new { x.ContractId, x.TreatmentId })
                    .IsUnique()
                    .HasFilter("[TreatmentId] IS NOT NULL");
                e.HasOne(x => x.Contract).WithMany(c => c.Items).HasForeignKey(x => x.ContractId);
                e.HasOne(x => x.Treatment).WithMany().HasForeignKey(x => x.TreatmentId);
            });

            mb.Entity<ContractPayment>(e =>
            {
                e.ToTable("ContractPayment", "Corporate");
                e.HasKey(x => x.ContractPaymentId);
                e.Property(x => x.ConfirmationCode).HasMaxLength(100);
                e.Property(x => x.Notes).HasMaxLength(300);
                e.HasOne(x => x.Contract).WithMany(c => c.Payments).HasForeignKey(x => x.ContractId);
                e.HasOne(x => x.PaymentMethod).WithMany().HasForeignKey(x => x.PaymentMethodId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<Member>(e =>
            {
                e.ToTable("Member", "Corporate");
                e.HasKey(x => x.MemberId);
                e.Property(x => x.FirstName).HasMaxLength(100);
                e.Property(x => x.LastName).HasMaxLength(100);
                e.Property(x => x.Mobile).HasMaxLength(20);
                e.Property(x => x.AccessCode).HasMaxLength(12).IsUnicode(false);
                e.Property(x => x.Notes).HasMaxLength(500);
                e.Property(x => x.RowVersion).IsRowVersion();
                e.HasIndex(x => x.AccessCode).IsUnique();
                e.HasIndex(x => new { x.CompanyId, x.Mobile })
                    .IsUnique()
                    .HasFilter("[IsDeleted] = 0");
                e.HasOne(x => x.Company).WithMany(c => c.Members).HasForeignKey(x => x.CompanyId);
                e.HasOne(x => x.Patient).WithMany().HasForeignKey(x => x.PatientId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<ServiceCredit>(e =>
            {
                e.ToTable("ServiceCredit", "Corporate");
                e.HasKey(x => x.ServiceCreditId);
                e.Property(x => x.Status).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.VoidReason).HasMaxLength(500);
                e.Property(x => x.RowVersion).IsRowVersion();
               //// e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId);
                e.HasOne(x => x.Member).WithMany(m => m.ServiceCredits).HasForeignKey(x => x.MemberId);

                e.HasOne(x => x.ContractItem).WithMany().HasForeignKey(x => x.ContractItemId);
                e.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId);
                e.HasOne(x => x.Treatment).WithMany().HasForeignKey(x => x.TreatmentId);
                e.HasOne(x => x.UsedByUser).WithMany().HasForeignKey(x => x.UsedByUserId);
                e.HasOne(x => x.UsedReservation).WithMany().HasForeignKey(x => x.UsedReservationId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<AmountCredit>(e =>
            {
                e.ToTable("AmountCredit", "Corporate");
                e.HasKey(x => x.AmountCreditId);
                e.Property(x => x.Status).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.VoidReason).HasMaxLength(500);
                e.Property(x => x.RowVersion).IsRowVersion();
                e.Property(x => x.ReservedAmount).HasPrecision(18, 2);

                ///  e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId);
                e.HasOne(x => x.Member).WithMany(m => m.AmountCredits).HasForeignKey(x => x.MemberId);

                e.HasOne(x => x.ContractItem).WithMany().HasForeignKey(x => x.ContractItemId);
                e.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });

            mb.Entity<AmountCreditTransaction>(e =>
            {
                e.ToTable("AmountCreditTransaction", "Corporate");
                e.HasKey(x => x.TransactionId);
                e.Property(x => x.TxType).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.Reason).HasMaxLength(500);
                e.HasOne(x => x.AmountCredit).WithMany(a => a.Transactions).HasForeignKey(x => x.AmountCreditId);
                e.HasOne(x => x.Treatment).WithMany().HasForeignKey(x => x.TreatmentId);
                e.HasOne(x => x.Reservation).WithMany().HasForeignKey(x => x.ReservationId);
                e.HasOne(x => x.RevertsTransaction).WithMany().HasForeignKey(x => x.RevertsTxId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });
            mb.Entity<ReservationCredit>(e =>
            {
                e.ToTable("ReservationCredit", "Corporate");
                e.HasKey(x => x.ReservationCreditId);
                e.Property(x => x.CreditKind).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.Status).HasMaxLength(10).IsUnicode(false);
                e.Property(x => x.Amount).HasPrecision(18, 2);
                e.Property(x => x.RowVersion).IsRowVersion();
                e.HasIndex(x => x.ReservationId).IsUnique().HasFilter("[Status] <> 'CANCELLED'");
                e.HasOne(x => x.Reservation).WithMany().HasForeignKey(x => x.ReservationId);
                e.HasOne(x => x.Member).WithMany().HasForeignKey(x => x.MemberId);
                e.HasOne(x => x.Contract).WithMany().HasForeignKey(x => x.ContractId);
                e.HasOne(x => x.ServiceCredit).WithMany().HasForeignKey(x => x.ServiceCreditId);
                e.HasOne(x => x.AmountCredit).WithMany().HasForeignKey(x => x.AmountCreditId);
                e.HasOne(x => x.Treatment).WithMany().HasForeignKey(x => x.TreatmentId);
                e.HasOne(x => x.CreatedByUser).WithMany().HasForeignKey(x => x.CreatedByUserId);
            });
            mb.Entity<ActivityLog>(e =>
            {
                e.ToTable("ActivityLog", "Corporate");
                e.HasKey(x => x.LogId);
                e.Property(x => x.Action).HasMaxLength(30).IsUnicode(false);
                e.Property(x => x.Reason).HasMaxLength(500);
                e.Property(x => x.DataJson).HasColumnType("nvarchar(max)");
                e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId);
            });

            // همهٔ FKهای ماژول Corporate بدون حذف آبشاری (داده مالی نباید خودکار پاک شود)
            foreach (var fk in mb.Model.GetEntityTypes()
                         .Where(t => t.ClrType.Namespace == typeof(Company).Namespace)
                         .SelectMany(t => t.GetForeignKeys()))
            {
                fk.DeleteBehavior = DeleteBehavior.Restrict;
            }
        }
    }
}