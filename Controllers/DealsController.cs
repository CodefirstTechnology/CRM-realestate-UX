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

        public DealsController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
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
                    d.ExpectedCloseDate,
                    d.CreatedAt,
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.view");
            if (err != null) return err;

            var d = await _db.Deals.AsNoTracking()
                .Include(x => x.Lead)
                .Include(x => x.BuyerContact)
                .Include(x => x.Property)
                .Include(x => x.DealOwner)
                .Include(x => x.PaymentMilestones)
                .Include(x => x.Documents)
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);

            if (d == null) return NotFound();

            var stageHistories = await _db.DealStageHistories.AsNoTracking()
                .Where(h => h.DealId == id)
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync();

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
            var status = string.IsNullOrWhiteSpace(dto.Status) ? "Token Paid" : dto.Status.Trim();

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
                Status = status,
                LostReason = dto.LostReason?.Trim() ?? string.Empty,
                ExpectedCloseDate = dto.ExpectedCloseDate?.ToUniversalTime(),
                Notes = dto.Notes?.Trim() ?? string.Empty,
                IsActive = true,
            };

            await _db.Deals.AddAsync(deal);
            await _db.SaveChangesAsync();

            // Seed default booking document checklist
            var defaultDocs = new[] { "KYC ID", "Token Receipt", "Allotment Letter", "Sale Agreement", "RERA Doc", "Index II" };
            foreach (var dt in defaultDocs)
            {
                await _db.DealDocuments.AddAsync(new DealDocument
                {
                    DealId = deal.Id,
                    DocumentType = dt,
                    Title = dt,
                    IsVerified = dt == "Token Receipt" && deal.TokenAmount > 0,
                    VerifiedAt = dt == "Token Receipt" && deal.TokenAmount > 0 ? DateTime.UtcNow : null,
                });
            }

            if (deal.TokenAmount > 0)
            {
                await _db.DealPaymentMilestones.AddAsync(new DealPaymentMilestone
                {
                    DealId = deal.Id,
                    MilestoneTitle = "Booking Token",
                    DueDate = deal.TokenPaidAt ?? DateTime.UtcNow,
                    AmountDue = deal.TokenAmount,
                    AmountPaid = deal.TokenAmount,
                    PaidAt = deal.TokenPaidAt ?? DateTime.UtcNow,
                    PaymentReference = deal.TokenPaymentMode,
                    Status = "Paid",
                });
            }

            // Auto-sync property & lead status
            await SyncPropertyAndLeadStatusAsync(deal);
            await _db.SaveChangesAsync();

            return Ok(new { deal.Id, deal.DealNumber, deal.Status });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] DealUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;

            var deal = await _db.Deals.FirstOrDefaultAsync(d => d.Id == id && d.IsActive);
            if (deal == null) return NotFound();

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
            deal.Status = string.IsNullOrWhiteSpace(dto.Status) ? deal.Status : dto.Status.Trim();
            deal.LostReason = dto.LostReason?.Trim() ?? string.Empty;
            deal.ExpectedCloseDate = dto.ExpectedCloseDate?.ToUniversalTime();
            deal.Notes = dto.Notes?.Trim() ?? string.Empty;

            await SyncPropertyAndLeadStatusAsync(deal);
            await _db.SaveChangesAsync();
            return Ok(new { deal.Id, deal.DealNumber, deal.Status });
        }

        [HttpPatch("{id:int}/stage")]
        public async Task<IActionResult> UpdateStage(int id, [FromQuery] int userId, [FromBody] DealStageUpdateDto dto)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_db, _rbac, userId, "deals.change_status", "deals.edit");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Status)) return BadRequest("Stage status is required.");

            var nextStage = dto.Status.Trim();
            if (string.Equals(nextStage, "Lost", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(dto.LostReason))
                return BadRequest("Lost reason is required when marking a deal Lost.");

            var deal = await _db.Deals.FirstOrDefaultAsync(d => d.Id == id && d.IsActive);
            if (deal == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            _db.DealStageChangeComment = dto.Comment;
            deal.Status = nextStage;
            if (string.Equals(nextStage, "Lost", StringComparison.OrdinalIgnoreCase))
                deal.LostReason = dto.LostReason!.Trim();

            await SyncPropertyAndLeadStatusAsync(deal);
            await _db.SaveChangesAsync();
            return Ok(new { deal.Id, deal.Status });
        }

        [HttpPost("{id:int}/milestones")]
        public async Task<IActionResult> AddMilestone(int id, [FromQuery] int userId, [FromBody] MilestoneUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "deals.edit");
            if (err != null) return err;
            if (!await _db.Deals.AnyAsync(d => d.Id == id && d.IsActive)) return NotFound();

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
            if (!await _db.Deals.AnyAsync(d => d.Id == id && d.IsActive)) return NotFound();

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

            var deal = await _db.Deals.FirstOrDefaultAsync(d => d.Id == id && d.IsActive);
            if (deal == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            deal.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        private async Task SyncPropertyAndLeadStatusAsync(Deal deal)
        {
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
                        property.Status = "Available";
                    }
                    else if (deal.TokenAmount > 0 || deal.Status is "Token Paid" or "Hold" or "Agreement" or "Loan Processing" or "Registration")
                    {
                        property.Status = "Hold";
                    }
                }
            }

            if (deal.LeadId is > 0)
            {
                var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == deal.LeadId.Value);
                if (lead != null)
                {
                    if (string.Equals(deal.Status, "Closed Won", StringComparison.OrdinalIgnoreCase))
                        lead.Status = "Converted";
                    else if (!string.Equals(deal.Status, "Lost", StringComparison.OrdinalIgnoreCase) && lead.Status != "Converted")
                        lead.Status = "Negotiating";
                }
            }
        }
    }
}
