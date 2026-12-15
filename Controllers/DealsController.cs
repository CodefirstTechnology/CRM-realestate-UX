using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/deals")]
    [ApiController]
    public class DealsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;
        private readonly IDealStageTransitionValidator _stageValidator;

        public DealsController(
            RealEstateDbContext db,
            IRbacService rbac,
            IDealStageTransitionValidator stageValidator)
        {
            _db = db;
            _rbac = rbac;
            _stageValidator = stageValidator;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int userId, [FromQuery] string? search = null, [FromQuery] string? status = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.view");
            if (err != null) return err;

            var baseQ = _db.Deals.AsNoTracking()
                .Include(d => d.Lead)
                .Include(d => d.BuyerContact)
                .Include(d => d.Property)
                .Include(d => d.DealOwner)
                .Where(d => d.IsActive);

            var scoped = await RbacRecordScopeHelper.ApplyDealOwnerScopeAsync(_db, _rbac, userId, baseQ);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                scoped = scoped.Where(d =>
                    d.DealNumber.ToLower().Contains(term) ||
                    d.Title.ToLower().Contains(term) ||
                    (d.Property != null && d.Property.Title.ToLower().Contains(term)));
            }
            if (!string.IsNullOrWhiteSpace(status))
                scoped = scoped.Where(d => d.Status.ToLower() == status.Trim().ToLower());

            var nowUtc = DateTime.UtcNow.Date;
            var rows = await scoped.OrderByDescending(d => d.Id)
                .Select(d => new
                {
                    d.Id,
                    d.DealNumber,
                    d.Title,
                    d.LeadId,
                    leadName = d.Lead != null ? (d.Lead.FirstName + " " + d.Lead.LastName).Trim() : null,
                    d.BuyerContactId,
                    buyerName = d.BuyerContact != null
                        ? (d.BuyerContact.FirstName + " " + d.BuyerContact.LastName).Trim()
                        : (d.Lead != null ? (d.Lead.FirstName + " " + d.Lead.LastName).Trim() : "Buyer"),
                    buyerMobile = d.BuyerContact != null ? d.BuyerContact.Mobile : (d.Lead != null ? d.Lead.Mobile : ""),
                    d.PropertyId,
                    propertyCode = d.Property != null ? d.Property.PropertyCode : null,
                    propertyTitle = d.Property != null ? d.Property.Title : null,
                    propertyType = d.Property != null ? d.Property.PropertyType : null,
                    transactionType = d.Property != null ? d.Property.TransactionType : null,
                    locality = d.Property != null ? d.Property.Locality : null,
                    d.DealOwnerId,
                    dealOwnerName = d.DealOwner != null ? d.DealOwner.FullName : "Unassigned",
                    d.AgreedPrice,
                    d.TokenAmount,
                    d.TokenPaidAt,
                    d.TokenPaymentMode,
                    d.CommissionPercent,
                    d.CommissionAmount,
                    d.CommissionStatus,
                    d.Status,
                    d.LostReason,
                    d.ExpectedCloseDate,
                    d.CreatedAt,
                    verifiedDocsCount = d.Documents.Count(doc => doc.IsVerified),
                    totalDocsCount = d.Documents.Count(),
                    verifiedDocTypes = d.Documents.Where(doc => doc.IsVerified).Select(doc => doc.DocumentType).ToList(),
                    totalAmountPaid = d.PaymentMilestones.Sum(m => (decimal?)m.AmountPaid) ?? 0m,
                    hasOverdueMilestones = d.PaymentMilestones.Any(m => m.Status == "Overdue"),
                    hasPendingMilestones = d.PaymentMilestones.Any(m => m.Status == "Pending" || m.Status == "Overdue"),
                    hasDueUnpaidMilestones = d.PaymentMilestones.Any(m => m.DueDate != null && m.DueDate.Value.Date <= nowUtc && m.Status != "Paid"),
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.view");
            if (err != null) return err;

            var exists = await _db.Deals.AsNoTracking().AnyAsync(x => x.Id == id && x.IsActive);
            if (!exists) return NotFound();

            var scopedQ = await RbacRecordScopeHelper.ApplyDealOwnerScopeAsync(
                _db, _rbac, userId,
                _db.Deals.AsNoTracking().Where(x => x.IsActive && x.Id == id));

            var d = await scopedQ
                .Include(x => x.Lead)
                .Include(x => x.BuyerContact)
                .Include(x => x.Property)
                .Include(x => x.DealOwner)
                .Include(x => x.PaymentMilestones)
                .Include(x => x.Documents)
                .FirstOrDefaultAsync();

            if (d == null) return ApiForbiddenResult.Create("You do not have access to this booking.");

            var stageHistories = await _db.DealStageHistories.AsNoTracking()
                .Where(h => h.DealId == id)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

            var userIds = stageHistories
                .Where(h => h.ChangedByUserId.HasValue)
                .Select(h => h.ChangedByUserId!.Value)
                .Distinct()
                .ToList();

            var userNames = userIds.Count == 0
                ? new Dictionary<int, string>()
                : await _db.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.FullName);

            var activities = await _db.ActivityLogs.AsNoTracking()
                .Where(a => a.EntityType == "deal" && a.EntityId == id)
                .OrderByDescending(a => a.CreatedAt)
                .Take(40)
                .ToListAsync();

            return Ok(new
            {
                d.Id,
                d.DealNumber,
                d.Title,
                d.LeadId,
                leadName = d.Lead != null ? (d.Lead.FirstName + " " + d.Lead.LastName).Trim() : null,
                d.BuyerContactId,
                buyerName = d.BuyerContact != null
                    ? (d.BuyerContact.FirstName + " " + d.BuyerContact.LastName).Trim()
                    : (d.Lead != null ? (d.Lead.FirstName + " " + d.Lead.LastName).Trim() : "Buyer"),
                buyerMobile = d.BuyerContact != null ? d.BuyerContact.Mobile : (d.Lead != null ? d.Lead.Mobile : ""),
                buyerEmail = d.BuyerContact != null ? d.BuyerContact.Email : (d.Lead != null ? d.Lead.Email : ""),
                buyerAddress = d.BuyerContact?.Address ?? string.Empty,
                d.PropertyId,
                property = d.Property == null ? null : new
                {
                    d.Property.Id,
                    d.Property.PropertyCode,
                    d.Property.Title,
                    d.Property.ProjectName,
                    d.Property.PropertyType,
                    d.Property.TransactionType,
                    d.Property.Locality,
                    d.Property.City,
                    d.Property.ReraNumber,
                    d.Property.BhkConfig,
                    d.Property.CarpetAreaSqft,
                    d.Property.AskingPrice,
                    d.Property.Status,
                },
                d.DealOwnerId,
                dealOwnerName = d.DealOwner != null ? d.DealOwner.FullName : "Unassigned",
                d.AgreedPrice,
                d.TokenAmount,
                d.TokenPaidAt,
                d.TokenPaymentMode,
                d.CommissionPercent,
                d.CommissionAmount,
                d.CommissionStatus,
                d.Status,
                d.LostReason,
                d.ExpectedCloseDate,
                d.Notes,
                d.CreatedAt,
                paymentMilestones = d.PaymentMilestones
                    .OrderBy(m => m.DueDate ?? DateTime.MaxValue)
                    .ThenBy(m => m.Id)
                    .Select(m => new
                    {
                        m.Id,
                        m.DealId,
                        m.MilestoneTitle,
                        m.DueDate,
                        m.AmountDue,
                        m.AmountPaid,
                        m.PaidAt,
                        m.PaymentReference,
                        m.Status,
                        m.Notes,
                    })
                    .ToList(),
                documents = d.Documents
                    .OrderBy(doc => doc.Id)
                    .Select(doc => new
                    {
                        doc.Id,
                        doc.DealId,
                        doc.DocumentType,
                        doc.Title,
                        doc.IsVerified,
                        doc.VerifiedBy,
                        doc.VerifiedAt,
                        doc.FileUrl,
                        doc.Notes,
                        doc.UploadedAt,
                    })
                    .ToList(),
                stageHistories = stageHistories
                    .Select(h => new
                    {
                        h.Id,
                        h.DealId,
                        h.PreviousStage,
                        h.NewStage,
                        h.ChangedByUserId,
                        changedByUserName = h.ChangedByUserId.HasValue && userNames.TryGetValue(h.ChangedByUserId.Value, out var uname)
                            ? uname
                            : "System",
                        h.ChangedAt,
                        h.Comment,
                    })
                    .ToList(),
                activities,
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] DealUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.create");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Booking title is required.");

            var rawStatus = string.IsNullOrWhiteSpace(dto.Status) ? "Token Paid" : dto.Status.Trim();
            var normalizedStatus = _stageValidator.NormalizeStage(rawStatus);
            if (normalizedStatus == null)
            {
                return BadRequest(new
                {
                    code = "INVALID_STAGE",
                    message = $"Invalid deal stage '{rawStatus}'. Allowed stages: {string.Join(", ", DealStageTransitionValidator.CanonicalStages)}.",
                });
            }

            if (string.Equals(normalizedStatus, "Lost", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(dto.LostReason))
            {
                return BadRequest(new
                {
                    code = "LOST_REASON_REQUIRED",
                    message = "Lost reason is required when marking a deal Lost.",
                    targetStage = normalizedStatus,
                });
            }

            // Prevent double-booking a property
            if (dto.PropertyId is > 0 && !string.Equals(normalizedStatus, "Lost", StringComparison.Ordinal))
            {
                var bookingConflict = await ValidatePropertyNotDoubleBookedAsync(dto.PropertyId.Value, excludeDealId: null);
                if (bookingConflict != null) return bookingConflict;
            }

            AuditUserValidation.SetAuditUser(_db, userId);

            var ym = DateTime.UtcNow.ToString("yyyyMM");
            var prefix = $"BK-{ym}-";
            var count = await _db.Deals.CountAsync(d => d.DealNumber.StartsWith(prefix));
            var dealNumber = $"{prefix}{(count + 1):D4}";
            while (await _db.Deals.AnyAsync(d => d.DealNumber == dealNumber))
            {
                count++;
                dealNumber = $"{prefix}{(count + 1):D4}";
            }

            var commissionAmt = dto.CommissionAmount ?? Math.Round(dto.AgreedPrice * (dto.CommissionPercent / 100m), 2);

            var deal = new Deal
            {
                DealNumber = dealNumber,
                Title = dto.Title.Trim(),
                LeadId = dto.LeadId,
                BuyerContactId = dto.BuyerContactId,
                PropertyId = dto.PropertyId,
                DealOwnerId = dto.DealOwnerId ?? userId,
                AgreedPrice = dto.AgreedPrice,
                TokenAmount = dto.TokenAmount,
                TokenPaidAt = dto.TokenPaidAt?.ToUniversalTime() ?? (dto.TokenAmount > 0 ? DateTime.UtcNow : null),
                TokenPaymentMode = dto.TokenPaymentMode?.Trim() ?? string.Empty,
                CommissionPercent = dto.CommissionPercent,
                CommissionAmount = commissionAmt,
                CommissionStatus = string.IsNullOrWhiteSpace(dto.CommissionStatus) ? "Pending" : dto.CommissionStatus.Trim(),
                Status = normalizedStatus,
                LostReason = dto.LostReason?.Trim() ?? string.Empty,
                ExpectedCloseDate = dto.ExpectedCloseDate?.ToUniversalTime(),
                Notes = dto.Notes?.Trim() ?? string.Empty,
                IsActive = true,
            };

            // Seed default booking document checklist & token milestone in-memory first so gate checks see them
            var defaultDocs = new[] { "KYC ID", "Token Receipt", "Allotment Letter", "Sale Agreement", "RERA Doc", "Index II" };
            foreach (var dt in defaultDocs)
            {
                deal.Documents.Add(new DealDocument
                {
                    DocumentType = dt,
                    Title = dt,
                    IsVerified = dt == "Token Receipt" && deal.TokenAmount > 0,
                    VerifiedAt = dt == "Token Receipt" && deal.TokenAmount > 0 ? DateTime.UtcNow : null,
                });
            }

            if (deal.TokenAmount > 0)
            {
                deal.PaymentMilestones.Add(new DealPaymentMilestone
                {
                    MilestoneTitle = "Booking Token",
                    DueDate = deal.TokenPaidAt ?? DateTime.UtcNow,
                    AmountDue = deal.TokenAmount,
                    AmountPaid = deal.TokenAmount,
                    PaidAt = deal.TokenPaidAt ?? DateTime.UtcNow,
                    PaymentReference = deal.TokenPaymentMode,
                    Status = "Paid",
                });
            }

            // Enforce stage gates if creating directly in a gated stage (Agreement / Loan Processing / Registration / Closed Won)
            if (normalizedStatus is "Agreement" or "Loan Processing" or "Registration" or "Closed Won")
            {
                var tempDeal = new Deal
                {
                    AgreedPrice = deal.AgreedPrice,
                    PropertyId = deal.PropertyId,
                    BuyerContactId = deal.BuyerContactId,
                    LeadId = deal.LeadId,
                    Status = "Token Paid",
                    Documents = deal.Documents,
                    PaymentMilestones = deal.PaymentMilestones,
                };
                var validation = _stageValidator.Validate(tempDeal, normalizedStatus, dto.LostReason, dto.Comment ?? "Initial deal creation", canReopen: true);
                if (!validation.IsValid) return BuildStageValidationErrorResponse(validation);
            }

            await _db.Deals.AddAsync(deal);
            await _db.SaveChangesAsync();

            // Auto-sync property & lead status
            await SyncPropertyAndLeadStatusAsync(deal, previousStage: null, actorUserId: userId);
            await _db.SaveChangesAsync();

            return Ok(new { deal.Id, deal.DealNumber, deal.Status });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] DealUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Booking title is required.");

            var (deal, accessErr) = await FindScopedDealAsync(id, userId, includeChildren: true);
            if (accessErr != null) return accessErr;

            var previousStage = _stageValidator.NormalizeStage(deal!.Status) ?? deal.Status;
            var targetStageRaw = string.IsNullOrWhiteSpace(dto.Status) ? deal.Status : dto.Status.Trim();
            var canReopen = await CanUserReopenDealAsync(userId);

            // Apply updated core fields before running stage transition / gate checks
            AuditUserValidation.SetAuditUser(_db, userId);
            deal.Title = dto.Title.Trim();
            deal.LeadId = dto.LeadId;
            deal.BuyerContactId = dto.BuyerContactId;
            deal.PropertyId = dto.PropertyId;
            deal.DealOwnerId = dto.DealOwnerId;
            deal.AgreedPrice = dto.AgreedPrice;
            deal.TokenAmount = dto.TokenAmount;
            deal.TokenPaidAt = dto.TokenPaidAt?.ToUniversalTime();
            deal.TokenPaymentMode = dto.TokenPaymentMode?.Trim() ?? string.Empty;
            deal.CommissionPercent = dto.CommissionPercent;
            deal.CommissionAmount = dto.CommissionAmount ?? Math.Round(dto.AgreedPrice * (dto.CommissionPercent / 100m), 2);
            deal.CommissionStatus = string.IsNullOrWhiteSpace(dto.CommissionStatus) ? deal.CommissionStatus : dto.CommissionStatus.Trim();
            deal.ExpectedCloseDate = dto.ExpectedCloseDate?.ToUniversalTime();
            deal.Notes = dto.Notes?.Trim() ?? string.Empty;

            var validation = _stageValidator.Validate(deal, targetStageRaw, dto.LostReason, dto.Comment, canReopen);
            if (!validation.IsValid) return BuildStageValidationErrorResponse(validation);

            if (deal.PropertyId is > 0 && !string.Equals(validation.NormalizedStage, "Lost", StringComparison.Ordinal))
            {
                var bookingConflict = await ValidatePropertyNotDoubleBookedAsync(deal.PropertyId.Value, excludeDealId: deal.Id);
                if (bookingConflict != null) return bookingConflict;
            }

            _db.DealStageChangeComment = dto.Comment?.Trim();
            deal.Status = validation.NormalizedStage;
            deal.LostReason = string.Equals(validation.NormalizedStage, "Lost", StringComparison.Ordinal)
                ? (dto.LostReason?.Trim() ?? string.Empty)
                : (dto.LostReason?.Trim() ?? deal.LostReason);

            await SyncPropertyAndLeadStatusAsync(deal, previousStage, userId);
            await _db.SaveChangesAsync();
            return Ok(new { deal.Id, deal.DealNumber, deal.Status, deal.LostReason });
        }

        [HttpPatch("{id:int}/stage")]
        public async Task<IActionResult> UpdateStage(int id, [FromQuery] int userId, [FromBody] DealStageUpdateDto dto)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_db, _rbac, userId, "deals.change_status", "deals.edit");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Status))
                return BadRequest(new { code = "INVALID_STAGE", message = "Stage status is required." });

            var (deal, accessErr) = await FindScopedDealAsync(id, userId, includeChildren: true);
            if (accessErr != null) return accessErr;

            var previousStage = _stageValidator.NormalizeStage(deal!.Status) ?? deal.Status;
            var canReopen = await CanUserReopenDealAsync(userId);
            var validation = _stageValidator.Validate(deal, dto.Status, dto.LostReason, dto.Comment, canReopen);
            if (!validation.IsValid) return BuildStageValidationErrorResponse(validation);

            // Prevent double-booking when reopening from Lost into an active stage
            if (string.Equals(previousStage, "Lost", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(validation.NormalizedStage, "Lost", StringComparison.Ordinal) &&
                deal.PropertyId is > 0)
            {
                var bookingConflict = await ValidatePropertyNotDoubleBookedAsync(deal.PropertyId.Value, excludeDealId: deal.Id);
                if (bookingConflict != null) return bookingConflict;
            }

            AuditUserValidation.SetAuditUser(_db, userId);
            _db.DealStageChangeComment = dto.Comment?.Trim();
            deal.Status = validation.NormalizedStage;
            if (string.Equals(validation.NormalizedStage, "Lost", StringComparison.Ordinal))
            {
                deal.LostReason = dto.LostReason!.Trim();
            }

            await SyncPropertyAndLeadStatusAsync(deal, previousStage, userId);
            await _db.SaveChangesAsync();
            return Ok(new { deal.Id, deal.DealNumber, deal.Status, deal.LostReason });
        }

        [HttpPost("{id:int}/milestones")]
        public async Task<IActionResult> AddMilestone(int id, [FromQuery] int userId, [FromBody] MilestoneUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;

            var (_, accessErr) = await FindScopedDealAsync(id, userId);
            if (accessErr != null) return accessErr;

            AuditUserValidation.SetAuditUser(_db, userId);
            var milestone = new DealPaymentMilestone
            {
                DealId = id,
                MilestoneTitle = dto.MilestoneTitle.Trim(),
                DueDate = dto.DueDate?.ToUniversalTime(),
                AmountDue = dto.AmountDue,
                AmountPaid = dto.AmountPaid,
                PaidAt = dto.PaidAt?.ToUniversalTime() ?? (dto.Status == "Paid" ? DateTime.UtcNow : null),
                PaymentReference = dto.PaymentReference?.Trim() ?? string.Empty,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Pending" : dto.Status.Trim(),
                Notes = dto.Notes?.Trim() ?? string.Empty,
            };
            await _db.DealPaymentMilestones.AddAsync(milestone);
            await _db.SaveChangesAsync();
            return Ok(milestone);
        }

        [HttpPut("{id:int}/milestones/{milestoneId:int}")]
        public async Task<IActionResult> UpdateMilestone(int id, int milestoneId, [FromQuery] int userId, [FromBody] MilestoneUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;

            var (_, accessErr) = await FindScopedDealAsync(id, userId);
            if (accessErr != null) return accessErr;

            var m = await _db.DealPaymentMilestones.FirstOrDefaultAsync(x => x.Id == milestoneId && x.DealId == id);
            if (m == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            m.MilestoneTitle = dto.MilestoneTitle.Trim();
            m.DueDate = dto.DueDate?.ToUniversalTime();
            m.AmountDue = dto.AmountDue;
            m.AmountPaid = dto.AmountPaid;
            m.PaidAt = dto.PaidAt?.ToUniversalTime() ?? (dto.Status == "Paid" && m.PaidAt == null ? DateTime.UtcNow : m.PaidAt);
            m.PaymentReference = dto.PaymentReference?.Trim() ?? string.Empty;
            m.Status = dto.Status.Trim();
            m.Notes = dto.Notes?.Trim() ?? string.Empty;

            await _db.SaveChangesAsync();
            return Ok(m);
        }

        [HttpPost("{id:int}/documents")]
        public async Task<IActionResult> AddDocument(int id, [FromQuery] int userId, [FromBody] DealDocumentUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;

            var (_, accessErr) = await FindScopedDealAsync(id, userId);
            if (accessErr != null) return accessErr;

            AuditUserValidation.SetAuditUser(_db, userId);
            var doc = new DealDocument
            {
                DealId = id,
                DocumentType = string.IsNullOrWhiteSpace(dto.DocumentType) ? "KYC ID" : dto.DocumentType.Trim(),
                Title = string.IsNullOrWhiteSpace(dto.Title) ? dto.DocumentType : dto.Title.Trim(),
                IsVerified = dto.IsVerified,
                VerifiedBy = dto.IsVerified ? userId : null,
                VerifiedAt = dto.IsVerified ? DateTime.UtcNow : null,
                FileUrl = dto.FileUrl?.Trim() ?? string.Empty,
                Notes = dto.Notes?.Trim() ?? string.Empty,
            };
            await _db.DealDocuments.AddAsync(doc);
            await _db.SaveChangesAsync();
            return Ok(doc);
        }

        [HttpPatch("{id:int}/documents/{docId:int}/verify")]
        public async Task<IActionResult> ToggleVerifyDocument(int id, int docId, [FromQuery] int userId, [FromBody] DealDocumentUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;

            var (_, accessErr) = await FindScopedDealAsync(id, userId);
            if (accessErr != null) return accessErr;

            var doc = await _db.DealDocuments.FirstOrDefaultAsync(x => x.Id == docId && x.DealId == id);
            if (doc == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            doc.IsVerified = dto.IsVerified;
            doc.VerifiedBy = dto.IsVerified ? userId : null;
            doc.VerifiedAt = dto.IsVerified ? DateTime.UtcNow : null;
            if (!string.IsNullOrWhiteSpace(dto.FileUrl)) doc.FileUrl = dto.FileUrl.Trim();
            await _db.SaveChangesAsync();
            return Ok(doc);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.delete");
            if (err != null) return err;

            var (deal, accessErr) = await FindScopedDealAsync(id, userId);
            if (accessErr != null) return accessErr;

            AuditUserValidation.SetAuditUser(_db, userId);
            deal!.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        private async Task<(Deal? Deal, IActionResult? Error)> FindScopedDealAsync(int id, int userId, bool includeChildren = false)
        {
            var exists = await _db.Deals.AsNoTracking().AnyAsync(d => d.Id == id && d.IsActive);
            if (!exists) return (null, NotFound());

            IQueryable<Deal> baseQuery = _db.Deals.Where(d => d.IsActive && d.Id == id);
            if (includeChildren)
            {
                baseQuery = baseQuery
                    .Include(d => d.Documents)
                    .Include(d => d.PaymentMilestones);
            }

            var scoped = await RbacRecordScopeHelper.ApplyDealOwnerScopeAsync(_db, _rbac, userId, baseQuery);
            var deal = await scoped.FirstOrDefaultAsync();
            if (deal == null)
            {
                return (null, ApiForbiddenResult.Create("You do not have access to this booking."));
            }

            return (deal, null);
        }

        private async Task<bool> CanUserReopenDealAsync(int userId)
        {
            return await _rbac.IsAdminUserAsync(userId)
                || await _rbac.HasPermissionAsync(userId, "deals.reopen");
        }

        private IActionResult BuildStageValidationErrorResponse(DealStageValidationResult result)
        {
            var payload = new
            {
                code = result.Code,
                message = result.Message,
                targetStage = result.NormalizedStage,
                missingRequirements = result.MissingRequirements,
            };

            if (result.StatusCode == StatusCodes.Status403Forbidden)
            {
                return StatusCode(StatusCodes.Status403Forbidden, payload);
            }

            return BadRequest(payload);
        }

        private async Task<IActionResult?> ValidatePropertyNotDoubleBookedAsync(int propertyId, int? excludeDealId)
        {
            var property = await _db.Properties.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == propertyId && p.IsActive);

            if (property == null)
            {
                return BadRequest(new
                {
                    code = "PROPERTY_NOT_FOUND",
                    message = "Selected property does not exist or is inactive.",
                });
            }

            if (string.Equals(property.Status, "Sold", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(property.Status, "Rented", StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    code = "PROPERTY_ALREADY_BOOKED",
                    message = $"Property {property.PropertyCode} ({property.Title}) is already marked {property.Status}.",
                });
            }

            var conflictingDeal = await _db.Deals.AsNoTracking()
                .Where(d => d.IsActive && d.PropertyId == propertyId && d.Status != "Lost")
                .Where(d => !excludeDealId.HasValue || d.Id != excludeDealId.Value)
                .Select(d => new { d.DealNumber, d.Status })
                .FirstOrDefaultAsync();

            if (conflictingDeal != null)
            {
                return BadRequest(new
                {
                    code = "PROPERTY_ALREADY_BOOKED",
                    message = $"Property {property.PropertyCode} is already locked under active booking {conflictingDeal.DealNumber} ({conflictingDeal.Status}).",
                });
            }

            return null;
        }

        private async Task SyncPropertyAndLeadStatusAsync(Deal deal, string? previousStage, int actorUserId)
        {
            var otherActivePropertyDeals = deal.PropertyId is > 0
                ? await _db.Deals.AsNoTracking()
                    .Where(d => d.IsActive && d.Id != deal.Id && d.PropertyId == deal.PropertyId.Value && d.Status != "Lost")
                    .Select(d => d.Status)
                    .ToListAsync()
                : new List<string>();

            var hasOtherClosedWon = otherActivePropertyDeals.Any(s => string.Equals(s, "Closed Won", StringComparison.OrdinalIgnoreCase));

            if (deal.PropertyId is > 0)
            {
                var property = await _db.Properties.FirstOrDefaultAsync(p => p.Id == deal.PropertyId.Value);
                if (property != null)
                {
                    if (string.Equals(deal.Status, "Closed Won", StringComparison.OrdinalIgnoreCase))
                    {
                        property.Status = string.Equals(property.TransactionType, "Rent", StringComparison.OrdinalIgnoreCase)
                            ? "Rented"
                            : "Sold";
                    }
                    else if (string.Equals(deal.Status, "Lost", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!hasOtherClosedWon)
                        {
                            property.Status = otherActivePropertyDeals.Count > 0 ? "Hold" : "Available";
                        }
                    }
                    else if (string.Equals(previousStage, "Closed Won", StringComparison.OrdinalIgnoreCase))
                    {
                        // Reopening Closed Won: only revert to Hold if no other active deal exists for that property
                        if (otherActivePropertyDeals.Count == 0)
                        {
                            property.Status = "Hold";
                        }
                    }
                    else if (deal.TokenAmount > 0 || deal.Status is "Token Paid" or "Hold" or "Agreement" or "Loan Processing" or "Registration")
                    {
                        if (!hasOtherClosedWon)
                        {
                            property.Status = "Hold";
                        }
                    }
                }
            }

            if (deal.LeadId is > 0)
            {
                var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == deal.LeadId.Value);
                if (lead != null)
                {
                    if (string.Equals(deal.Status, "Closed Won", StringComparison.OrdinalIgnoreCase))
                    {
                        lead.Status = "Converted";
                    }
                    else if (string.Equals(previousStage, "Closed Won", StringComparison.OrdinalIgnoreCase) &&
                             string.Equals(lead.Status, "Converted", StringComparison.OrdinalIgnoreCase))
                    {
                        var actorName = await _db.Users.AsNoTracking()
                            .Where(u => u.Id == actorUserId)
                            .Select(u => u.FullName)
                            .FirstOrDefaultAsync() ?? "Admin";

                        await _db.ActivityLogs.AddAsync(new ActivityLog
                        {
                            EntityType = "deal",
                            EntityId = deal.Id,
                            ActionType = "reopen_warning",
                            ActorUserId = actorUserId,
                            ActorName = actorName,
                            FieldName = "lead_status",
                            OldValue = "Converted",
                            NewValue = "Converted",
                            Message = $"Warning: Deal reopened from Closed Won; linked buyer lead ({lead.FirstName} {lead.LastName}) remains 'Converted' unless manually changed.".Trim(),
                            CreatedAt = DateTime.UtcNow,
                        });
                    }
                    else if (!string.Equals(deal.Status, "Lost", StringComparison.OrdinalIgnoreCase) &&
                             !string.Equals(lead.Status, "Converted", StringComparison.OrdinalIgnoreCase))
                    {
                        lead.Status = "Negotiating";
                    }
                }
            }
        }
    }
}
