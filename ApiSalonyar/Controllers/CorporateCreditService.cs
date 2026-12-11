using System.Text.Json;
using ApiSalonyar.Models;
using ApiSalonyar.Models.Corporate;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Services
{
    public class CorporateCreditService
    {
        private readonly ClinicDbContext _db;
        public CorporateCreditService(ClinicDbContext db) => _db = db;

        // ── رزرو اعتبار (PENDING) ───────────────────────────────
        public async Task<(bool ok, string? error, int? reservationCreditId)> AttachAsync(
            int reservationId, int memberId, string kind,
            long? serviceCreditId, int? amountCreditId, decimal? amount, int? userId)
        {
            var exists = await _db.CorporateReservationCredits.AnyAsync(x =>
                x.ReservationId == reservationId && x.Status != CorpStatus.ResCreditCancelled);
            if (exists)
                return (false, "این رزرو قبلاً به اعتبار سازمانی متصل شده است.", null);

            var today = DateTime.Today;
            var now = DateTime.Now;

            var rc = new ReservationCredit
            {
                ReservationId = reservationId,
                MemberId = memberId,
                CreditKind = kind,
                Status = CorpStatus.ResCreditPending,
                CreatedAt = now,
                CreatedByUserId = userId
            };

            if (kind == CorpStatus.KindService)
            {
                if (!serviceCreditId.HasValue)
                    return (false, "اعتبار خدمت مشخص نشده است.", null);

                var n = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET Status = {CorpStatus.ServiceReserved}
                    WHERE ServiceCreditId = {serviceCreditId.Value}
                      AND MemberId = {memberId}
                      AND Status = {CorpStatus.ServiceUnused}
                      AND ExpiryDate >= {today}");

                if (n == 0)
                    return (false, "این جلسه در دسترس نیست (استفاده شده، منقضی یا متعلق به این فرد نیست).", null);

                var svc = await _db.CorporateServiceCredits.AsNoTracking()
                    .FirstAsync(x => x.ServiceCreditId == serviceCreditId.Value);

                rc.ServiceCreditId = svc.ServiceCreditId;
                rc.TreatmentId = svc.TreatmentId;
                rc.ContractId = svc.ContractId;
            }
            else if (kind == CorpStatus.KindAmount)
            {
                if (!amountCreditId.HasValue || !amount.HasValue || amount.Value <= 0)
                    return (false, "اعتبار مبلغی یا مبلغ مصرف مشخص نیست.", null);

                var amt = amount.Value;
                var n = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET ReservedAmount = ReservedAmount + {amt}
                    WHERE AmountCreditId = {amountCreditId.Value}
                      AND MemberId = {memberId}
                      AND Status = {CorpStatus.AmountActive}
                      AND ExpiryDate >= {today}
                      AND UsedAmount + ReservedAmount + {amt} <= Amount");

                if (n == 0)
                    return (false, "موجودی اعتبار کافی نیست یا اعتبار منقضی/باطل است.", null);

                var ac = await _db.CorporateAmountCredits.AsNoTracking()
                    .FirstAsync(x => x.AmountCreditId == amountCreditId.Value);

                rc.AmountCreditId = ac.AmountCreditId;
                rc.Amount = amt;
                rc.ContractId = ac.ContractId;
            }
            else
            {
                return (false, "نوع اعتبار نامعتبر است.", null);
            }

            _db.CorporateReservationCredits.Add(rc);
            _db.CorporateActivityLogs.Add(new ActivityLog
            {
                Action = CorpAction.CreditReserved,
                ContractId = rc.ContractId,
                MemberId = memberId,
                ServiceCreditId = rc.ServiceCreditId,
                AmountCreditId = rc.AmountCreditId,
                DataJson = JsonSerializer.Serialize(new { ReservationId = reservationId, Kind = kind, rc.Amount }),
                UserId = userId,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();
            return (true, null, rc.ReservationCreditId);
        }

        // ── مصرف قطعی (وقتی رزرو «انجام شد» می‌شود) ─────────────
        public async Task<(bool ok, string? error)> ConsumeAsync(int reservationId, int? userId)
        {
            var rc = await _db.CorporateReservationCredits
                .FirstOrDefaultAsync(x => x.ReservationId == reservationId && x.Status == CorpStatus.ResCreditPending);
            if (rc == null) return (true, null); // اعتباری برای این رزرو نیست

            var now = DateTime.Now;

            if (rc.CreditKind == CorpStatus.KindService)
            {
                var n = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.ServiceCredit
                    SET Status = {CorpStatus.ServiceUsed},
                        UsedAt = {now},
                        UsedByUserId = {userId},
                        UsedReservationId = {reservationId}
                    WHERE ServiceCreditId = {rc.ServiceCreditId}
                      AND Status = {CorpStatus.ServiceReserved}");

                if (n == 0) return (false, "وضعیت اعتبار خدمت تغییر کرده است.");
            }
            else
            {
                var amt = rc.Amount!.Value;
                var n = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                    UPDATE Corporate.AmountCredit
                    SET ReservedAmount = ReservedAmount - {amt},
                        UsedAmount = UsedAmount + {amt},
                        Status = CASE WHEN UsedAmount + {amt} >= Amount
                                      THEN {CorpStatus.AmountDepleted}
                                      ELSE Status END
                    WHERE AmountCreditId = {rc.AmountCreditId}
                      AND ReservedAmount >= {amt}");

                if (n == 0) return (false, "مبلغ رزروشده اعتبار یافت نشد.");

                _db.CorporateAmountCreditTransactions.Add(new AmountCreditTransaction
                {
                    AmountCreditId = rc.AmountCreditId!.Value,
                    TxType = CorpStatus.TxUse,
                    Amount = amt,
                    TreatmentId = rc.TreatmentId,
                    ReservationId = reservationId,
                    CreatedAt = now,
                    CreatedByUserId = userId
                });
            }

            rc.Status = CorpStatus.ResCreditConsumed;
            rc.ConsumedAt = now;

            _db.CorporateActivityLogs.Add(new ActivityLog
            {
                Action = CorpAction.CreditUsed,
                ContractId = rc.ContractId,
                MemberId = rc.MemberId,
                ServiceCreditId = rc.ServiceCreditId,
                AmountCreditId = rc.AmountCreditId,
                DataJson = JsonSerializer.Serialize(new { ReservationId = reservationId, Kind = rc.CreditKind, rc.Amount }),
                UserId = userId,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();
            return (true, null);
        }

        // ── آزادسازی (لغو یا حذف رزرو) ─────────────────────────

        public async Task<(bool ok, string? error)> ReleaseAsync(int reservationId, int? userId = null)
        {
            var rc = await _db.CorporateReservationCredits
                .FirstOrDefaultAsync(x => x.ReservationId == reservationId &&
                    (x.Status == CorpStatus.ResCreditPending || x.Status == CorpStatus.ResCreditConsumed));
            if (rc == null) return (true, null);

            var now = DateTime.Now;
            var wasConsumed = rc.Status == CorpStatus.ResCreditConsumed;

            if (rc.CreditKind == CorpStatus.KindService)
            {
                if (!wasConsumed)
                {
                    await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.ServiceCredit
                SET Status = {CorpStatus.ServiceUnused}
                WHERE ServiceCreditId = {rc.ServiceCreditId}
                  AND Status = {CorpStatus.ServiceReserved}");
                }
                else
                {
                    await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.ServiceCredit
                SET Status = {CorpStatus.ServiceUnused},
                    UsedAt = NULL, UsedByUserId = NULL, UsedReservationId = NULL
                WHERE ServiceCreditId = {rc.ServiceCreditId}
                  AND Status = {CorpStatus.ServiceUsed}
                  AND UsedReservationId = {reservationId}");
                }
            }
            else
            {
                var amt = rc.Amount!.Value;
                if (!wasConsumed)
                {
                    await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.AmountCredit
                SET ReservedAmount = ReservedAmount - {amt}
                WHERE AmountCreditId = {rc.AmountCreditId}
                  AND ReservedAmount >= {amt}");
                }
                else
                {
                    var n = await _db.Database.ExecuteSqlInterpolatedAsync($@"
                UPDATE Corporate.AmountCredit
                SET UsedAmount = UsedAmount - {amt},
                    Status = CASE WHEN Status = {CorpStatus.AmountDepleted}
                                  THEN {CorpStatus.AmountActive} ELSE Status END
                WHERE AmountCreditId = {rc.AmountCreditId}
                  AND UsedAmount >= {amt}");

                    if (n > 0)
                    {
                        var orig = await _db.CorporateAmountCreditTransactions
                            .Where(t => t.AmountCreditId == rc.AmountCreditId
                                     && t.ReservationId == reservationId
                                     && t.TxType == CorpStatus.TxUse
                                     && !_db.CorporateAmountCreditTransactions.Any(r => r.RevertsTxId == t.TransactionId))
                            .OrderByDescending(t => t.TransactionId)
                            .FirstOrDefaultAsync();

                        if (orig != null)
                        {
                            _db.CorporateAmountCreditTransactions.Add(new AmountCreditTransaction
                            {
                                AmountCreditId = rc.AmountCreditId!.Value,
                                TxType = CorpStatus.TxRevert,
                                Amount = amt,
                                TreatmentId = rc.TreatmentId,
                                ReservationId = reservationId,
                                RevertsTxId = orig.TransactionId,
                                Reason = "لغو یا حذف رزرو",
                                CreatedAt = now,
                                CreatedByUserId = userId
                            });
                        }
                    }
                }
            }

            rc.Status = CorpStatus.ResCreditCancelled;
            rc.CancelledAt = now;

            _db.CorporateActivityLogs.Add(new ActivityLog
            {
                Action = CorpAction.ReservationFreed,
                ContractId = rc.ContractId,
                MemberId = rc.MemberId,
                ServiceCreditId = rc.ServiceCreditId,
                AmountCreditId = rc.AmountCreditId,
                DataJson = JsonSerializer.Serialize(new { ReservationId = reservationId, Kind = rc.CreditKind, WasConsumed = wasConsumed }),
                UserId = userId,
                CreatedAt = now
            });

            await _db.SaveChangesAsync();
            return (true, null);
        }
    }
}