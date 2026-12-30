using System.Text;
using ApiSalonyar.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ApiSalonyar.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly ClinicDbContext _context;
        public DashboardController(ClinicDbContext context) => _context = context;

        [HttpGet]
        public async Task<ActionResult<object>> GetStats()
        {
            var today = DateTime.Today;
            var tomorrow = today.AddDays(1);
            var weekStart = today.AddDays(-(int)today.DayOfWeek);
            var monthStart = new DateTime(today.Year, today.Month, 1);
            var weekAhead = today.AddDays(7);

            // مراجعه‌کنندگان
            var totalPatients = await _context.Patients
                .CountAsync(x => !x.IsDeleted);
            var newPatientsThisWeek = await _context.Patients
                .CountAsync(x => !x.IsDeleted && x.CreatedAt >= weekStart);
            var newPatientsThisMonth = await _context.Patients
                .CountAsync(x => !x.IsDeleted && x.CreatedAt >= monthStart);

            // رزروهای امروز
            var todayReservations = await _context.RoomReservations
                .CountAsync(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow);

            var todayByStatus = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow)
                .GroupBy(x => x.ReservationStatusId)
                .Select(g => new { statusId = g.Key, count = g.Count() })
                .ToListAsync();

            // لیست کامل برنامه امروز (به ترتیب ساعت)
            var todayReservationsList = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow)
                .OrderBy(x => x.StartTime)
                .Select(x => new
                {
                    reservationId = x.ReservationId,
                    patientName = x.Patient != null ? x.Patient.FirstName + " " + x.Patient.LastName : "—",
                    roomTitle = x.Room != null ? x.Room.Title : "—",
                    staffName = x.Staff != null ? x.Staff.FullName : "—",
                    treatmentTitle = x.Treatment != null ? x.Treatment.Title : "—",
                    startTime = x.StartTime,
                    endTime = x.EndTime,
                    reservationStatusId = x.ReservationStatusId,
                    notes = x.Notes,
                })
                .ToListAsync();

            // مراجعات این ماه
            var visitsThisMonth = await _context.PatientVisits
                .CountAsync(x => !x.IsDeleted && x.VisitDate >= monthStart);

            // پرکارترین خدمات این ماه
            var topTreatments = await _context.PatientVisits
                .Where(x => !x.IsDeleted && x.VisitDate >= monthStart)
                .GroupBy(x => x.TreatmentId)
                .Select(g => new {
                    treatmentId = g.Key,
                    count = g.Count()
                })
                .OrderByDescending(x => x.count)
                .Take(5)
                .Join(_context.Treatments,
                    v => v.treatmentId,
                    t => t.TreatmentId,
                    (v, t) => new { t.Title, v.count })
                .ToListAsync();

            // رزروهای ۷ روز آینده
            var upcomingReservations = await _context.RoomReservations
                .Include(x => x.Patient)
                .Include(x => x.Treatment)
                .Include(x => x.Room)
                .Include(x => x.Staff)
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today &&
                    x.ReservationDate <= weekAhead &&
                    x.ReservationStatusId != 4) // لغو شده نباشه
                .OrderBy(x => x.ReservationDate)
                .ThenBy(x => x.StartTime)
                .Take(8)
                .ToListAsync();

            var upcomingReservationsCount = await _context.RoomReservations
                .CountAsync(x => !x.IsDeleted &&
                    x.ReservationDate >= today &&
                    x.ReservationDate <= weekAhead &&
                    x.ReservationStatusId != 4);

            // اشغال اتاق‌ها امروز
            var totalRooms = await _context.Rooms.CountAsync(x => !x.IsDeleted && x.IsActive == true);
            var occupiedRooms = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow &&
                    x.ReservationStatusId != 4)
                .Select(x => x.RoomId)
                .Distinct()
                .CountAsync();
            var occupiedRoomIds = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow &&
                    x.ReservationStatusId != 4)
                .Select(x => x.RoomId)
                .Distinct()
                .ToListAsync();

            // پکیج‌های فعال (بدون مبالغ مالی — فقط تعداد و جلسات)
            var activePackages = await _context.PatientPackages
                .Include(x => x.Patient)
                .Include(x => x.PackageTemplate)
                .Where(x => !x.IsDeleted && x.Status == "ACTIVE")
                .ToListAsync();
            var expiringLimit = today.AddDays(7);
            var expiringPackagesCount = activePackages.Count(x => x.ExpiryDate <= expiringLimit);
            var remainingSessionsTotal = activePackages
                .Where(x => x.TotalSessions.HasValue)
                .Sum(x => Math.Max(0, x.TotalSessions!.Value - x.UsedSessions));
            var expiringPackages = activePackages
                .Where(x => x.ExpiryDate <= expiringLimit)
                .OrderBy(x => x.ExpiryDate)
                .Take(6)
                .Select(x => new
                {
                    patientPackageId = x.PatientPackageId,
                    patientName = x.Patient != null ? x.Patient.FirstName + " " + x.Patient.LastName : "—",
                    title = !string.IsNullOrEmpty(x.Title) ? x.Title : (x.PackageTemplate != null ? x.PackageTemplate.Title : "پکیج"),
                    expiryDate = x.ExpiryDate,
                    remainingSessions = x.TotalSessions.HasValue
                        ? Math.Max(0, x.TotalSessions.Value - x.UsedSessions) : (int?)null,
                })
                .ToList();

            // همکاران فعال و وضعیت امروز
            var activeStaff = await _context.staff
                .Where(x => !x.IsDeleted && x.IsActive == true)
                .OrderBy(x => x.FullName)
                .ToListAsync();
            var offTodayIds = await _context.StaffSchedules
                .Where(x => !x.IsDeleted && x.ScheduleDate >= today && x.ScheduleDate < tomorrow && !x.IsWorkDay)
                .Select(x => x.StaffId)
                .ToListAsync();
            var activeStaffIds = activeStaff.Select(s => s.StaffId).ToHashSet();
            var offTodaySet = offTodayIds.Where(id => activeStaffIds.Contains(id)).ToHashSet();
            var todayResCountByStaff = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= today && x.ReservationDate < tomorrow &&
                    x.ReservationStatusId != 4)
                .GroupBy(x => x.StaffId)
                .Select(g => new { staffId = g.Key, count = g.Count() })
                .ToListAsync();
            var staffTodayCounts = todayResCountByStaff.ToDictionary(x => x.staffId, x => x.count);
            var staffToday = activeStaff.Select(s => new
            {
                staffId = s.StaffId,
                fullName = s.FullName,
                isWorking = !offTodaySet.Contains(s.StaffId),
                reservationsCount = staffTodayCounts.TryGetValue(s.StaffId, out var c) ? c : 0,
            }).ToList();

            // عملکرد همکاران این ماه (بر اساس رزروهای غیرلغو‌شده)
            var monthResRaw = await _context.RoomReservations
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= monthStart && x.ReservationDate < tomorrow &&
                    x.ReservationStatusId != 4)
                .Select(x => new { x.StaffId, x.ReservationStatusId })
                .ToListAsync();
            var monthResByStaff = monthResRaw
                .GroupBy(x => x.StaffId)
                .Select(g => new
                {
                    staffId = g.Key,
                    total = g.Count(),
                    completed = g.Count(x => x.ReservationStatusId == 3),
                })
                .ToList();
            var staffPerformanceThisMonth = monthResByStaff
                .Where(x => activeStaffIds.Contains(x.staffId))
                .OrderByDescending(x => x.completed)
                .ThenByDescending(x => x.total)
                .Take(5)
                .Select(x => new
                {
                    staffId = x.staffId,
                    staffName = activeStaff.FirstOrDefault(s => s.StaffId == x.staffId)?.FullName ?? "—",
                    total = x.total,
                    completed = x.completed,
                })
                .ToList();

            return Ok(new
            {
                totalPatients,
                newPatientsThisWeek,
                newPatientsThisMonth,
                todayReservations,
                todayByStatus,
                todayReservationsList,
                visitsThisMonth,
                topTreatments,
                upcomingReservations,
                upcomingReservationsCount,
                totalRooms,
                occupiedRooms,
                occupiedRoomIds,
                occupancyPercent = totalRooms > 0
                    ? (int)Math.Round((double)occupiedRooms / totalRooms * 100)
                    : 0,
                activePackagesCount = activePackages.Count,
                expiringPackagesCount,
                remainingSessionsTotal,
                expiringPackages,
                activeStaffCount = activeStaff.Count,
                offStaffTodayCount = offTodaySet.Count,
                staffToday,
                staffPerformanceThisMonth,
            });
        }



        // ── جستجوی سراسری داشبورد ─────────────────────────────────────────
        // بازه پیش‌فرض: ۴۵ روز گذشته تا ۱۵ روز آینده
        // جستجو روی: نام/تماس مراجعه‌کننده، شماره فاکتور، شماره پکیج،
        // یادداشت رزرو، کد پرداخت، کد گیفت کارت و کد سازمانی
        [HttpGet("global-search")]
        public async Task<ActionResult<object>> GlobalSearch(
            [FromQuery] string? q,
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to)
        {
            var rawTerm = (q ?? "").Trim();
            var term = NormalizeDigits(rawTerm);
            var today = DateTime.Today;
            var fromDate = (from ?? today.AddDays(-45)).Date;
            var toDate = (to ?? today.AddDays(15)).Date;
            if (toDate < fromDate) (fromDate, toDate) = (toDate, fromDate);
            var fromDt = fromDate;
            var toExclusive = toDate.AddDays(1);

            if (term.Length < 2)
            {
                return Ok(new
                {
                    query = rawTerm,
                    fromDate,
                    toDate,
                    total = 0,
                    results = new List<object>(),
                });
            }

            var digits = new string(term.Where(char.IsDigit).ToArray());
            // اگر کاربر چند کلمه نوشت (مثل «میلاد احمدی»)، همه کلمه‌ها باید در نام/یادداشت باشند
            var tokens = rawTerm
                .Normalize(System.Text.NormalizationForm.FormKC)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                .Select(t => NormalizeDigits(t).Trim())
                .Where(t => t.Length > 0)
                .ToArray();
            if (tokens.Length == 0) tokens = new[] { term };
            var hits = new List<SearchHit>();

            // ۱) مشخصات خود مراجعه‌کننده: نام، موبایل، تلفن، کد ملی
            IQueryable<Patient> profileQuery;
            if (digits.Length == 0)
            {
                // جستجوی نام بدون عدد: هر کلمه باید جایی در «نام + فاصله + نام خانوادگی» باشد
                profileQuery = _context.Patients.Where(p => !p.IsDeleted);
                foreach (var token in tokens)
                {
                    var tk = token;
                    profileQuery = profileQuery.Where(p => (p.FirstName + " " + p.LastName).Contains(tk));
                }
            }
            else
            {
                var d = digits;
                profileQuery = _context.Patients.Where(p => !p.IsDeleted && (
                    (p.FirstName + " " + p.LastName).Contains(term) ||
                    p.Mobile.Contains(d) ||
                    (p.Phone != null && p.Phone.Contains(d)) ||
                    (p.NationalCode != null && p.NationalCode.Contains(d))));
            }
            var profileMatches = await profileQuery
                .Where(p =>
                    (p.CreatedAt >= fromDt && p.CreatedAt < toExclusive) ||
                    _context.RoomReservations.Any(r => !r.IsDeleted && r.PatientId == p.PatientId &&
                        r.ReservationDate >= fromDt && r.ReservationDate < toExclusive) ||
                    _context.Invoices.Any(i => !i.IsDeleted && i.PatientId == p.PatientId &&
                        i.InvoiceDate >= fromDt && i.InvoiceDate < toExclusive) ||
                    _context.PatientPackages.Any(pk => !pk.IsDeleted && pk.PatientId == p.PatientId &&
                        pk.PurchaseDate >= fromDt && pk.PurchaseDate < toExclusive))
                .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .Take(30)
                .Select(p => new { p.PatientId, p.FirstName, p.LastName, p.Mobile, p.Phone, p.NationalCode, p.CreatedAt })
                .ToListAsync();

            foreach (var p in profileMatches)
            {
                var fullName = (p.FirstName + " " + p.LastName).Trim();
                var matchedBy = "نام";
                if (digits.Length > 0)
                {
                    if (p.Mobile != null && p.Mobile.Contains(digits)) matchedBy = "شماره تماس";
                    else if (p.Phone != null && p.Phone.Contains(digits)) matchedBy = "تلفن";
                    else if (p.NationalCode != null && p.NationalCode.Contains(digits)) matchedBy = "کد ملی";
                }
                hits.Add(new SearchHit
                {
                    PatientId = p.PatientId,
                    PatientName = fullName,
                    Mobile = p.Mobile,
                    Type = "patient",
                    Label = "مشخصات مراجعه‌کننده",
                    Value = matchedBy == "نام" ? fullName : $"{matchedBy}: {(matchedBy == "تلفن" ? p.Phone : matchedBy == "کد ملی" ? p.NationalCode : p.Mobile)}",
                    Detail = matchedBy == "نام" && !string.IsNullOrEmpty(p.Mobile) ? $"موبایل: {p.Mobile}" : fullName,
                    Date = p.CreatedAt,
                });
            }

            // ۱-ب) یادداشت خود مراجعه‌کننده — هر کلمه جستجو باید در یادداشت باشد
            IQueryable<Patient> patientNoteQuery = _context.Patients.Where(p => !p.IsDeleted && p.Notes != null);
            foreach (var token in tokens)
            {
                var tk = token;
                patientNoteQuery = patientNoteQuery.Where(p => p.Notes!.Contains(tk));
            }
            var patientNoteMatches = await patientNoteQuery
                .Where(p =>
                    (p.CreatedAt >= fromDt && p.CreatedAt < toExclusive) ||
                    _context.RoomReservations.Any(r => !r.IsDeleted && r.PatientId == p.PatientId &&
                        r.ReservationDate >= fromDt && r.ReservationDate < toExclusive) ||
                    _context.Invoices.Any(i => !i.IsDeleted && i.PatientId == p.PatientId &&
                        i.InvoiceDate >= fromDt && i.InvoiceDate < toExclusive) ||
                    _context.PatientPackages.Any(pk => !pk.IsDeleted && pk.PatientId == p.PatientId &&
                        pk.PurchaseDate >= fromDt && pk.PurchaseDate < toExclusive))
                .OrderByDescending(p => p.UpdatedAt ?? p.CreatedAt)
                .Take(30)
                .Select(p => new { p.PatientId, p.FirstName, p.LastName, p.Mobile, p.Notes, p.CreatedAt })
                .ToListAsync();

            foreach (var p in patientNoteMatches)
            {
                var fullName = (p.FirstName + " " + p.LastName).Trim();
                hits.Add(new SearchHit
                {
                    PatientId = p.PatientId,
                    PatientName = fullName,
                    Mobile = p.Mobile,
                    Type = "patient",
                    Label = "یادداشت مراجعه‌کننده",
                    Value = Truncate(p.Notes, 90),
                    Detail = !string.IsNullOrEmpty(p.Mobile) ? $"موبایل: {p.Mobile}" : fullName,
                    Date = p.CreatedAt,
                });
            }

            // ۲) یادداشت‌های رزرو — هر کلمه جستجو باید در یادداشت باشد
            IQueryable<RoomReservation> noteQuery = _context.RoomReservations
                .Where(r => !r.IsDeleted &&
                    r.ReservationDate >= fromDt && r.ReservationDate < toExclusive &&
                    r.Notes != null);
            foreach (var token in tokens)
            {
                var tk = token;
                noteQuery = noteQuery.Where(r => r.Notes!.Contains(tk));
            }
            var noteMatches = await noteQuery
                .OrderByDescending(r => r.ReservationDate).ThenByDescending(r => r.StartTime)
                .Take(40)
                .Select(r => new
                {
                    r.PatientId,
                    PatientName = r.Patient != null ? r.Patient.FirstName + " " + r.Patient.LastName : "—",
                    Mobile = r.Patient != null ? r.Patient.Mobile : null,
                    r.ReservationDate,
                    r.StartTime,
                    r.Notes,
                    TreatmentTitle = r.Treatment != null ? r.Treatment.Title : null,
                    RoomTitle = r.Room != null ? r.Room.Title : null,
                })
                .ToListAsync();

            foreach (var r in noteMatches)
            {
                var detail = string.Join(" — ", new[]
                {
                    r.TreatmentTitle,
                    r.RoomTitle != null ? $"اتاق {r.RoomTitle}" : null,
                    r.StartTime != TimeSpan.Zero ? r.StartTime.ToString(@"hh\:mm") : null,
                }.Where(x => !string.IsNullOrWhiteSpace(x)));
                hits.Add(new SearchHit
                {
                    PatientId = r.PatientId,
                    PatientName = r.PatientName,
                    Mobile = r.Mobile,
                    Type = "reservation",
                    Label = "یادداشت رزرو",
                    Value = Truncate(r.Notes, 90),
                    Detail = detail,
                    Date = r.ReservationDate,
                });
            }

            // ۳) شماره فاکتور
            IQueryable<Invoice> invoiceQuery = _context.Invoices
                .Where(i => !i.IsDeleted && i.PatientId != null &&
                    i.InvoiceDate >= fromDt && i.InvoiceDate < toExclusive &&
                    i.InvoiceNumber.Contains(term));
            if (digits.Length > 0)
            {
                var d = digits;
                invoiceQuery = _context.Invoices.Where(i => !i.IsDeleted && i.PatientId != null &&
                    i.InvoiceDate >= fromDt && i.InvoiceDate < toExclusive &&
                    (i.InvoiceNumber.Contains(term) || i.InvoiceNumber.Contains(d)));
            }
            var invoiceMatches = await invoiceQuery
                .OrderByDescending(i => i.InvoiceDate)
                .Take(40)
                .Select(i => new
                {
                    PatientId = i.PatientId ?? 0,
                    PatientName = i.Patient != null ? i.Patient.FirstName + " " + i.Patient.LastName : "—",
                    Mobile = i.Patient != null ? i.Patient.Mobile : null,
                    i.InvoiceNumber,
                    i.InvoiceDate,
                    i.Status,
                })
                .ToListAsync();

            foreach (var i in invoiceMatches)
            {
                hits.Add(new SearchHit
                {
                    PatientId = i.PatientId > 0 ? i.PatientId : (int?)null,
                    PatientName = i.PatientName,
                    Mobile = i.Mobile,
                    Type = "invoice",
                    Label = "شماره فاکتور",
                    Value = i.InvoiceNumber,
                    Detail = $"وضعیت: {InvoiceStatusLabel(i.Status)}",
                    Date = i.InvoiceDate,
                });
            }

            // ۴) شماره پکیج یا کد گیفت کارتِ پکیج
            var hasPkgNum = int.TryParse(digits, out var pkgNum);
            IQueryable<PatientPackage> packageQuery;
            if (hasPkgNum)
            {
                packageQuery = _context.PatientPackages.Where(pk => !pk.IsDeleted &&
                    pk.PurchaseDate >= fromDt && pk.PurchaseDate < toExclusive &&
                    (pk.PatientPackageId == pkgNum ||
                     (pk.GiftCode != null && (pk.GiftCode.Contains(term) || pk.GiftCode.Contains(digits)))));
            }
            else
            {
                packageQuery = _context.PatientPackages.Where(pk => !pk.IsDeleted &&
                    pk.PurchaseDate >= fromDt && pk.PurchaseDate < toExclusive &&
                    pk.GiftCode != null && (pk.GiftCode.Contains(term) || pk.GiftCode.Contains(digits)));
            }
            var packageMatches = await packageQuery
                .OrderByDescending(pk => pk.PurchaseDate)
                .Take(40)
                .Select(pk => new
                {
                    pk.PatientPackageId,
                    pk.PatientId,
                    PatientName = pk.Patient != null ? pk.Patient.FirstName + " " + pk.Patient.LastName : "—",
                    Mobile = pk.Patient != null ? pk.Patient.Mobile : null,
                    pk.PurchaseDate,
                    pk.Title,
                    TemplateTitle = pk.PackageTemplate != null ? pk.PackageTemplate.Title : null,
                    pk.GiftCode,
                })
                .ToListAsync();

            foreach (var pk in packageMatches)
            {
                var title = !string.IsNullOrWhiteSpace(pk.Title) ? pk.Title : (pk.TemplateTitle ?? "پکیج");
                if (hasPkgNum && pk.PatientPackageId == pkgNum)
                {
                    hits.Add(new SearchHit
                    {
                        PatientId = pk.PatientId,
                        PatientName = pk.PatientName,
                        Mobile = pk.Mobile,
                        Type = "package",
                        Label = "شماره پکیج",
                        Value = $"#{pk.PatientPackageId}",
                        Detail = title,
                        Date = pk.PurchaseDate,
                    });
                }
                if (!string.IsNullOrWhiteSpace(pk.GiftCode) && MatchesCode(pk.GiftCode, term, digits))
                {
                    hits.Add(new SearchHit
                    {
                        PatientId = pk.PatientId,
                        PatientName = pk.PatientName,
                        Mobile = pk.Mobile,
                        Type = "giftcard",
                        Label = "کد گیفت کارت",
                        Value = pk.GiftCode,
                        Detail = $"پکیج: {title}",
                        Date = pk.PurchaseDate,
                    });
                }
            }

            // ۴-ب) یادداشت پکیج — هر کلمه جستجو باید در یادداشت پکیج باشد
            IQueryable<PatientPackage> pkgNoteQuery = _context.PatientPackages.Where(pk => !pk.IsDeleted &&
                pk.PurchaseDate >= fromDt && pk.PurchaseDate < toExclusive && pk.Notes != null);
            foreach (var token in tokens)
            {
                var tk = token;
                pkgNoteQuery = pkgNoteQuery.Where(pk => pk.Notes!.Contains(tk));
            }
            var pkgNoteMatches = await pkgNoteQuery
                .OrderByDescending(pk => pk.PurchaseDate)
                .Take(40)
                .Select(pk => new
                {
                    pk.PatientPackageId,
                    pk.PatientId,
                    PatientName = pk.Patient != null ? pk.Patient.FirstName + " " + pk.Patient.LastName : "—",
                    Mobile = pk.Patient != null ? pk.Patient.Mobile : null,
                    pk.PurchaseDate,
                    pk.Title,
                    TemplateTitle = pk.PackageTemplate != null ? pk.PackageTemplate.Title : null,
                    pk.Notes,
                })
                .ToListAsync();

            foreach (var pk in pkgNoteMatches)
            {
                var title = !string.IsNullOrWhiteSpace(pk.Title) ? pk.Title : (pk.TemplateTitle ?? "پکیج");
                hits.Add(new SearchHit
                {
                    PatientId = pk.PatientId,
                    PatientName = pk.PatientName,
                    Mobile = pk.Mobile,
                    Type = "package",
                    Label = "یادداشت پکیج",
                    Value = Truncate(pk.Notes, 90),
                    Detail = $"پکیج #{pk.PatientPackageId} — {title}",
                    Date = pk.PurchaseDate,
                });
            }

            // ۵) کد پرداخت (کد تایید / شماره پیگیری)
            IQueryable<Payment> paymentQuery;
            if (digits.Length > 0)
            {
                var d = digits;
                paymentQuery = _context.Payments.Where(p => !p.IsDeleted &&
                    p.PaidAt >= fromDt && p.PaidAt < toExclusive &&
                    p.Invoice != null && p.Invoice.PatientId != null &&
                    ((p.ConfirmationCode != null && (p.ConfirmationCode.Contains(term) || p.ConfirmationCode.Contains(d))) ||
                     (p.ReferenceNumber != null && (p.ReferenceNumber.Contains(term) || p.ReferenceNumber.Contains(d)))));
            }
            else
            {
                paymentQuery = _context.Payments.Where(p => !p.IsDeleted &&
                    p.PaidAt >= fromDt && p.PaidAt < toExclusive &&
                    p.Invoice != null && p.Invoice.PatientId != null &&
                    ((p.ConfirmationCode != null && p.ConfirmationCode.Contains(term)) ||
                     (p.ReferenceNumber != null && p.ReferenceNumber.Contains(term))));
            }
            var paymentMatches = await paymentQuery
                .OrderByDescending(p => p.PaidAt)
                .Take(40)
                .Select(p => new
                {
                    PaymentId = p.PaymentId,
                    PatientId = p.Invoice!.PatientId ?? 0,
                    PatientName = p.Invoice.Patient != null ? p.Invoice.Patient.FirstName + " " + p.Invoice.Patient.LastName : "—",
                    Mobile = p.Invoice.Patient != null ? p.Invoice.Patient.Mobile : null,
                    InvoiceNumber = p.Invoice.InvoiceNumber,
                    MethodTitle = p.PaymentMethod != null ? p.PaymentMethod.Title : null,
                    p.ConfirmationCode,
                    p.ReferenceNumber,
                    p.PaidAt,
                })
                .ToListAsync();

            foreach (var p in paymentMatches)
            {
                var code = !string.IsNullOrWhiteSpace(p.ConfirmationCode) ? p.ConfirmationCode : p.ReferenceNumber;
                var matchedCode = code ?? "";
                if (!string.IsNullOrWhiteSpace(p.ConfirmationCode) && !MatchesCode(p.ConfirmationCode, term, digits))
                    matchedCode = p.ReferenceNumber ?? code ?? "";
                hits.Add(new SearchHit
                {
                    PatientId = p.PatientId > 0 ? p.PatientId : (int?)null,
                    PatientName = p.PatientName,
                    Mobile = p.Mobile,
                    Type = "payment",
                    Label = "کد پرداخت",
                    Value = matchedCode,
                    Detail = string.Join(" — ", new[]
                    {
                        !string.IsNullOrWhiteSpace(p.MethodTitle) ? $"روش: {p.MethodTitle}" : null,
                        $"فاکتور: {p.InvoiceNumber}",
                    }.Where(x => x != null)),
                    Date = p.PaidAt,
                });
            }

            // ۶) کارت هدیه (کد کارت)
            IQueryable<GiftCard> giftCardQuery;
            if (digits.Length > 0)
            {
                var d = digits;
                giftCardQuery = _context.GiftCards.Where(g => !g.IsDeleted &&
                    g.CreatedAt >= fromDt && g.CreatedAt < toExclusive &&
                    (g.Code.Contains(term) || g.Code.Contains(d)));
            }
            else
            {
                giftCardQuery = _context.GiftCards.Where(g => !g.IsDeleted &&
                    g.CreatedAt >= fromDt && g.CreatedAt < toExclusive &&
                    g.Code.Contains(term));
            }
            List<GiftCardRow> giftCardMatches;
            try
            {
                giftCardMatches = await giftCardQuery
                    .OrderByDescending(g => g.CreatedAt)
                    .Take(40)
                    .Select(g => new GiftCardRow
                    {
                        Code = g.Code,
                        CreatedAt = g.CreatedAt,
                        SenderPatientId = g.SenderPatientId,
                        RecipientPatientId = g.RecipientPatientId,
                        SenderName = g.SenderName,
                        RecipientName = g.RecipientName,
                        SenderMobile = g.SenderMobile,
                        RecipientMobile = g.RecipientMobile,
                        SenderPatientName = g.SenderPatient != null ? g.SenderPatient.FirstName + " " + g.SenderPatient.LastName : null,
                        RecipientPatientName = g.RecipientPatient != null ? g.RecipientPatient.FirstName + " " + g.RecipientPatient.LastName : null,
                        SenderPatientMobile = g.SenderPatient != null ? g.SenderPatient.Mobile : null,
                        RecipientPatientMobile = g.RecipientPatient != null ? g.RecipientPatient.Mobile : null,
                    })
                    .ToListAsync();
            }
            catch
            {
                // در صورت نبودن جدول کارت هدیه در دیتابیس، جستجو نباید از کار بیفتد
                giftCardMatches = new List<GiftCardRow>();
            }

            // ۷) کد سازمانی (اعضای سازمانی)
            IQueryable<ApiSalonyar.Models.Corporate.Member> corpQuery;
            if (digits.Length > 0)
            {
                var d = digits;
                corpQuery = _context.CorporateMembers.Where(m => !m.IsDeleted &&
                    m.CreatedAt >= fromDt && m.CreatedAt < toExclusive &&
                    (m.AccessCode.Contains(term) || m.AccessCode.Contains(d)));
            }
            else
            {
                corpQuery = _context.CorporateMembers.Where(m => !m.IsDeleted &&
                    m.CreatedAt >= fromDt && m.CreatedAt < toExclusive &&
                    m.AccessCode.Contains(term));
            }
            var corpMatches = await corpQuery
                .OrderByDescending(m => m.CreatedAt)
                .Take(40)
                .Select(m => new
                {
                    m.MemberId,
                    m.PatientId,
                    m.FirstName,
                    m.LastName,
                    m.Mobile,
                    m.AccessCode,
                    m.CreatedAt,
                    CompanyName = m.Company != null ? m.Company.Name : null,
                })
                .ToListAsync();

            // اگر کارت هدیه یا عضو سازمانی به پرونده مراجعه‌کننده وصل نبود، با شماره موبایل پیدا می‌کنیم
            var needMobiles = corpMatches
                .Where(m => m.PatientId == null && !string.IsNullOrWhiteSpace(m.Mobile))
                .Select(m => m.Mobile.Trim()).Distinct()
                .Concat(giftCardMatches
                    .Where(g => g.RecipientPatientId == null && g.SenderPatientId == null)
                    .Select(g => (g.RecipientPatientMobile ?? g.RecipientMobile ?? g.SenderPatientMobile ?? g.SenderMobile ?? "").Trim())
                    .Where(x => x.Length > 0).Distinct())
                .ToList();

            var patientByMobile = new Dictionary<string, (int PatientId, string Name)>();
            if (needMobiles.Count > 0)
            {
                var foundPatients = await _context.Patients
                    .Where(p => !p.IsDeleted && needMobiles.Contains(p.Mobile))
                    .Select(p => new { p.PatientId, p.Mobile, p.FirstName, p.LastName })
                    .ToListAsync();
                foreach (var p in foundPatients)
                {
                    var key = (p.Mobile ?? "").Trim();
                    if (!patientByMobile.ContainsKey(key))
                        patientByMobile[key] = (p.PatientId, (p.FirstName + " " + p.LastName).Trim());
                }
            }

            foreach (var g in giftCardMatches)
            {
                int? patientId = g.RecipientPatientId ?? g.SenderPatientId;
                var patientName = g.RecipientPatientId != null ? g.RecipientPatientName
                    : g.SenderPatientId != null ? g.SenderPatientName : null;
                var mobile = g.RecipientPatientId != null ? g.RecipientPatientMobile
                    : g.SenderPatientId != null ? g.SenderPatientMobile : null;
                if (patientId == null)
                {
                    var fallbackMobile = (g.RecipientMobile ?? g.SenderMobile ?? "").Trim();
                    if (fallbackMobile.Length > 0 && patientByMobile.TryGetValue(fallbackMobile, out var found))
                    {
                        patientId = found.PatientId;
                        patientName = found.Name;
                        mobile = fallbackMobile;
                    }
                }
                var receiver = !string.IsNullOrWhiteSpace(g.RecipientName) ? g.RecipientName : g.RecipientPatientName;
                hits.Add(new SearchHit
                {
                    PatientId = patientId,
                    PatientName = patientName ?? receiver ?? g.SenderName ?? "—",
                    Mobile = mobile,
                    Type = "giftcard",
                    Label = "کد گیفت کارت",
                    Value = g.Code,
                    Detail = string.IsNullOrWhiteSpace(receiver) ? "کارت هدیه" : $"کارت هدیه — گیرنده: {receiver}",
                    Date = g.CreatedAt,
                });
            }

            foreach (var m in corpMatches)
            {
                var fullName = (m.FirstName + " " + m.LastName).Trim();
                int? patientId = m.PatientId;
                var patientName = fullName;
                var mobile = m.Mobile;
                if (patientId == null && !string.IsNullOrWhiteSpace(m.Mobile) &&
                    patientByMobile.TryGetValue(m.Mobile.Trim(), out var found))
                {
                    patientId = found.PatientId;
                    patientName = found.Name;
                }
                hits.Add(new SearchHit
                {
                    PatientId = patientId,
                    PatientName = patientName,
                    Mobile = mobile,
                    Type = "corporate",
                    Label = "کد سازمانی",
                    Value = m.AccessCode,
                    Detail = $"سازمان: {m.CompanyName ?? "—"} — {fullName}",
                    Date = m.CreatedAt,
                });
            }

            // گروه‌بندی بر اساس مراجعه‌کننده
            var results = hits
                .Where(h => h.PatientId.HasValue || !string.IsNullOrWhiteSpace(h.PatientName))
                .GroupBy(h => h.PatientId.HasValue
                    ? "p:" + h.PatientId.Value
                    : "x:" + (h.PatientName ?? "") + "|" + (h.Mobile ?? ""))
                .Select(g =>
                {
                    var first = g.First();
                    return new
                    {
                        patientId = first.PatientId,
                        patientName = first.PatientName,
                        mobile = first.Mobile,
                        lastDate = g.Max(x => x.Date),
                        matches = g
                            .GroupBy(x => x.Label + "|" + x.Value)
                            .Select(mg => mg.OrderByDescending(x => x.Date).First())
                            .OrderByDescending(x => x.Date)
                            .Take(12)
                            .Select(x => new
                            {
                                type = x.Type,
                                label = x.Label,
                                value = x.Value,
                                detail = x.Detail,
                                date = x.Date,
                            })
                            .ToList(),
                    };
                })
                .OrderByDescending(x => x.lastDate)
                .Take(50)
                .ToList();

            return Ok(new
            {
                query = rawTerm,
                fromDate,
                toDate,
                total = results.Count,
                results,
            });
        }

        private static string NormalizeDigits(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            var sb = new StringBuilder(input.Length);
            foreach (var ch in input)
            {
                if (ch >= '\u06F0' && ch <= '\u06F9') sb.Append((char)('0' + (ch - '\u06F0')));      // ۰-۹
                else if (ch >= '\u0660' && ch <= '\u0669') sb.Append((char)('0' + (ch - '\u0660'))); // ٠-٩
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        private static bool MatchesCode(string stored, string term, string digits)
        {
            if (string.IsNullOrEmpty(stored)) return false;
            return stored.Contains(term) || (digits.Length > 0 && stored.Contains(digits));
        }

        private static string Truncate(string? value, int max)
        {
            if (string.IsNullOrEmpty(value)) return "";
            return value.Length <= max ? value : value.Substring(0, max) + "…";
        }

        private static string InvoiceStatusLabel(string? status)
        {
            switch ((status ?? "").Trim().ToUpperInvariant())
            {
                case "PAID": return "پرداخت‌شده";
                case "PENDING": return "در انتظار پرداخت";
                case "PARTIAL": return "پرداخت ناقص";
                case "CANCELLED":
                case "CANCELED": return "لغو شده";
                default: return string.IsNullOrWhiteSpace(status) ? "—" : status!;
            }
        }

        private sealed class GiftCardRow
        {
            public string Code { get; set; } = "";
            public DateTime CreatedAt { get; set; }
            public int? SenderPatientId { get; set; }
            public int? RecipientPatientId { get; set; }
            public string? SenderName { get; set; }
            public string? RecipientName { get; set; }
            public string? SenderMobile { get; set; }
            public string? RecipientMobile { get; set; }
            public string? SenderPatientName { get; set; }
            public string? RecipientPatientName { get; set; }
            public string? SenderPatientMobile { get; set; }
            public string? RecipientPatientMobile { get; set; }
        }

        private sealed class SearchHit
        {
            public int? PatientId { get; set; }
            public string PatientName { get; set; } = "—";
            public string? Mobile { get; set; }
            public string Type { get; set; } = "";
            public string Label { get; set; } = "";
            public string Value { get; set; } = "";
            public string? Detail { get; set; }
            public DateTime Date { get; set; }
        }

        // گزارش مراجعات مراجعه‌کنندگان - فیلتر بر اساس تاریخ
        [HttpGet("patient-visits-report")]
        public async Task<ActionResult<object>> PatientVisitsReport(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to,
            [FromQuery] int? patientId)
        {
            var query = _context.PatientVisits
                .Include(x => x.Patient)
                .Include(x => x.Staff)
                .Include(x => x.Treatment)
                .Where(x => !x.IsDeleted);

            if (from.HasValue) query = query.Where(x => x.VisitDate >= from.Value);
            if (to.HasValue) query = query.Where(x => x.VisitDate <= to.Value);
            if (patientId.HasValue) query = query.Where(x => x.PatientId == patientId.Value);

            var visits = await query.OrderByDescending(x => x.VisitDate).ToListAsync();

            return Ok(new
            {
                totalVisits = visits.Count,
                visits = visits,
                byTreatment = visits.GroupBy(x => x.Treatment?.Title ?? "نامشخص")
                                      .Select(g => new { name = g.Key, count = g.Count() })
                                      .OrderByDescending(x => x.count).ToList(),
            });
        }

        // گزارش اشغال اتاق‌ها
        [HttpGet("room-occupancy-report")]
        public async Task<ActionResult<object>> RoomOccupancyReport(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to)
        {
            var fromDate = from ?? DateTime.Today.AddDays(-30);
            var toDate = to ?? DateTime.Today;

            var reservations = await _context.RoomReservations
                .Include(x => x.Room)
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= fromDate &&
                    x.ReservationDate <= toDate)
                .ToListAsync();

            var rooms = await _context.Rooms
                .Where(x => !x.IsDeleted && x.IsActive == true)
                .ToListAsync();

            var totalDays = (toDate - fromDate).Days + 1;

            var byRoom = rooms.Select(r => {
                var roomRes = reservations.Where(x => x.RoomId == r.RoomId).ToList();
                return new
                {
                    roomName = r.Title,
                    totalReservations = roomRes.Count,
                    completedCount = roomRes.Count(x => x.ReservationStatusId == 3),
                    cancelledCount = roomRes.Count(x => x.ReservationStatusId == 4),
                    occupancyDays = roomRes.Select(x => x.ReservationDate).Distinct().Count(),
                    occupancyPercent = totalDays > 0
                        ? (int)Math.Round((double)roomRes.Select(x => x.ReservationDate).Distinct().Count() / totalDays * 100)
                        : 0,
                };
            }).ToList();

            return Ok(new
            {
                fromDate = fromDate,
                toDate = toDate,
                totalReservations = reservations.Count,
                byRoom = byRoom,
                byStatus = reservations
                    .GroupBy(x => x.ReservationStatusId)
                    .Select(g => new { statusId = g.Key, count = g.Count() })
                    .ToList(),
            });
        }

        // گزارش عملکرد کارکنان
        [HttpGet("staff-performance-report")]
        public async Task<ActionResult<object>> StaffPerformanceReport(
            [FromQuery] DateTime? from,
            [FromQuery] DateTime? to)
        {
            var fromDate = from ?? DateTime.Today.AddDays(-30);
            var toDate = to ?? DateTime.Today;

            var visits = await _context.PatientVisits
                .Include(x => x.Staff)
                .Include(x => x.Treatment)
                .Where(x => !x.IsDeleted &&
                    x.VisitDate >= fromDate &&
                    x.VisitDate <= toDate)
                .ToListAsync();

            var reservations = await _context.RoomReservations
                .Include(x => x.Staff)
                .Where(x => !x.IsDeleted &&
                    x.ReservationDate >= fromDate &&
                    x.ReservationDate <= toDate)
                .ToListAsync();

            var staffList = await _context.staff
                .Where(x => !x.IsDeleted && x.IsActive == true)
                .ToListAsync();

            var byStaff = staffList.Select(s => {
                var staffVisits = visits.Where(x => x.StaffId == s.StaffId).ToList();
                var staffRes = reservations.Where(x => x.StaffId == s.StaffId).ToList();
                return new
                {
                    staffName = s.FullName,
                    totalVisits = staffVisits.Count,
                    totalReservations = staffRes.Count,
                    completedRes = staffRes.Count(x => x.ReservationStatusId == 3),
                    cancelledRes = staffRes.Count(x => x.ReservationStatusId == 4),
                    topTreatments = staffVisits
                        .GroupBy(x => x.Treatment?.Title ?? "نامشخص")
                        .Select(g => new { name = g.Key, count = g.Count() })
                        .OrderByDescending(x => x.count)
                        .Take(3)
                        .ToList(),
                };
            })
            .Where(x => x.totalVisits > 0 || x.totalReservations > 0)
            .OrderByDescending(x => x.totalVisits)
            .ToList();

            return Ok(new
            {
                fromDate = fromDate,
                toDate = toDate,
                totalVisits = visits.Count,
                byStaff = byStaff,
            });
        }
    }
}
