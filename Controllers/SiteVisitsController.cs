using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/site-visits")]
    [ApiController]
    public class SiteVisitsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public SiteVisitsController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int userId,
            [FromQuery] string? tab = "all",
            [FromQuery] string? search = null,
            [FromQuery] string? date = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.view");
            if (err != null) return err;

            var baseQ = _db.SiteVisits.AsNoTracking()
                .Include(v => v.Lead)
                .Include(v => v.Property)
                .Include(v => v.Agent)
                .Where(v => v.IsActive);

            var scoped = await RbacRecordScopeHelper.ApplySiteVisitScopeAsync(_db, _rbac, userId, baseQ);

            if (!string.IsNullOrWhiteSpace(date))
            {
                var (_, dateStart, dateEnd) = IstDateWindowHelper.ResolveDayWindowUtc(date);
                scoped = scoped.Where(v => v.ScheduledAt >= dateStart && v.ScheduledAt < dateEnd);
            }
            else
            {
                var (_, todayStart, todayEnd) = IstDateWindowHelper.ResolveDayWindowUtc(null);

                switch ((tab ?? "all").Trim().ToLowerInvariant())
                {
                    case "today":
                        scoped = scoped.Where(v => v.ScheduledAt >= todayStart && v.ScheduledAt < todayEnd);
                        break;
                    case "upcoming":
                        scoped = scoped.Where(v => v.ScheduledAt >= todayStart && (v.VisitStatus == "Scheduled" || v.VisitStatus == "Rescheduled"));
                        break;
                    case "completed":
                        scoped = scoped.Where(v => v.VisitStatus == "Completed");
                        break;
                }
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                scoped = scoped.Where(v =>
                    v.VisitCode.ToLower().Contains(term) ||
                    v.Lead.FirstName.ToLower().Contains(term) ||
                    v.Lead.LastName.ToLower().Contains(term) ||
                    v.Lead.Mobile.ToLower().Contains(term) ||
                    v.Property.Title.ToLower().Contains(term) ||
                    v.Property.Locality.ToLower().Contains(term));
            }

            var rows = await scoped.OrderByDescending(v => v.ScheduledAt)
                .Select(v => new
                {
                    v.Id,
                    v.VisitCode,
                    v.LeadId,
                    leadName = (v.Lead.FirstName + " " + v.Lead.LastName).Trim(),
                    leadMobile = v.Lead.Mobile,
                    v.PropertyId,
                    propertyCode = v.Property.PropertyCode,
                    propertyTitle = v.Property.Title,
                    locality = v.Property.Locality,
                    city = v.Property.City,
                    v.AgentId,
                    agentName = v.Agent != null ? v.Agent.FullName : "Unassigned",
                    v.ScheduledAt,
                    v.CompletedAt,
                    v.PickupRequired,
                    v.VisitStatus,
                    v.BuyerInterest,
                    v.Outcome,
                    v.FeedbackNotes,
                    v.NextFollowupAt,
                    v.CreatedAt,
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpPost]
        public async Task<IActionResult> Schedule([FromQuery] int userId, [FromBody] SiteVisitUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.create");
            if (err != null) return err;
            if (dto == null || dto.LeadId <= 0 || dto.PropertyId <= 0)
                return BadRequest("Lead and Property are required.");

            var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == dto.LeadId && l.IsActive);
            if (lead == null) return BadRequest("Selected buyer lead not found.");
            var property = await _db.Properties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == dto.PropertyId && p.IsActive);
            if (property == null) return BadRequest("Selected property not found.");

            AuditUserValidation.SetAuditUser(_db, userId);

            var year = DateTime.UtcNow.Year;
            var prefix = $"VST-{year}-";
            var count = await _db.SiteVisits.CountAsync(v => v.VisitCode.StartsWith(prefix));
            var code = $"{prefix}{(count + 1):D4}";
            while (await _db.SiteVisits.AnyAsync(v => v.VisitCode == code))
            {
                count++;
                code = $"{prefix}{(count + 1):D4}";
            }

            var visit = new SiteVisit
            {
                VisitCode = code,
                LeadId = dto.LeadId,
                PropertyId = dto.PropertyId,
                AgentId = dto.AgentId ?? lead.LeadOwnerId ?? userId,
                ScheduledAt = dto.ScheduledAt.ToUniversalTime(),
                PickupRequired = dto.PickupRequired,
                VisitStatus = string.IsNullOrWhiteSpace(dto.VisitStatus) ? "Scheduled" : dto.VisitStatus.Trim(),
                BuyerInterest = dto.BuyerInterest?.Trim() ?? string.Empty,
                Outcome = dto.Outcome?.Trim() ?? string.Empty,
                FeedbackNotes = dto.FeedbackNotes?.Trim() ?? string.Empty,
                NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime(),
                IsActive = true,
            };

            await _db.SiteVisits.AddAsync(visit);

            if (lead.Status is "New" or "Contacted" or "Qualified")
            {
                lead.Status = "Visit Scheduled";
            }

            await _db.SaveChangesAsync();
            return Ok(new { visit.Id, visit.VisitCode, visit.VisitStatus });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] SiteVisitUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.edit");
            if (err != null) return err;
            if (dto == null || dto.LeadId <= 0 || dto.PropertyId <= 0)
                return BadRequest("Lead and Property are required.");

            var visit = await _db.SiteVisits.FirstOrDefaultAsync(v => v.Id == id && v.IsActive);
            if (visit == null) return NotFound();

            var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == dto.LeadId && l.IsActive);
            if (lead == null) return BadRequest("Selected buyer lead not found.");
            var propertyExists = await _db.Properties.AsNoTracking().AnyAsync(p => p.Id == dto.PropertyId && p.IsActive);
            if (!propertyExists) return BadRequest("Selected property not found.");

            await using var tx = await _db.Database.BeginTransactionAsync();
            AuditUserValidation.SetAuditUser(_db, userId);

            var nextStatus = string.IsNullOrWhiteSpace(dto.VisitStatus) ? "Scheduled" : dto.VisitStatus.Trim();
            visit.LeadId = dto.LeadId;
            visit.PropertyId = dto.PropertyId;
            visit.AgentId = dto.AgentId;
            visit.ScheduledAt = dto.ScheduledAt.ToUniversalTime();
            visit.PickupRequired = dto.PickupRequired;
            visit.VisitStatus = nextStatus;
            visit.CompletedAt = nextStatus == "Completed" ? (visit.CompletedAt ?? DateTime.UtcNow) : null;
            visit.BuyerInterest = dto.BuyerInterest?.Trim() ?? string.Empty;
            visit.Outcome = dto.Outcome?.Trim() ?? string.Empty;
            visit.FeedbackNotes = dto.FeedbackNotes?.Trim() ?? string.Empty;
            visit.NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime();

            if (nextStatus == "Completed")
            {
                if (lead.Status is "New" or "Contacted" or "Qualified" or "Visit Scheduled")
                {
                    lead.Status = "Visit Done";
                }
                if (visit.NextFollowupAt.HasValue)
                {
                    lead.NextFollowupAt = visit.NextFollowupAt;
                }
            }

            await _db.SaveChangesAsync();

            int? dealId = null;
            var dealCreated = false;
            if (string.Equals(visit.Outcome, "Positive", StringComparison.OrdinalIgnoreCase))
            {
                (dealId, dealCreated) = await EnsureDealFromPositiveOutcomeAsync(visit, lead, userId);
            }

            await tx.CommitAsync();

            var visitSummary = new
            {
                visit.Id,
                visit.VisitCode,
                visit.VisitStatus,
                visit.BuyerInterest,
                visit.Outcome,
                visit.LeadId,
                visit.PropertyId,
            };

            return Ok(new
            {
                visit.Id,
                visit.VisitCode,
                visit.VisitStatus,
                visit.Outcome,
                siteVisit = visitSummary,
                dealId,
                dealCreated,
            });
        }

        [HttpPost("{id:int}/complete")]
        public async Task<IActionResult> CompleteAndLogFeedback(int id, [FromQuery] int userId, [FromBody] CompleteSiteVisitDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.edit");
            if (err != null) return err;

            var visit = await _db.SiteVisits.FirstOrDefaultAsync(v => v.Id == id && v.IsActive);
            if (visit == null) return NotFound();

            await using var tx = await _db.Database.BeginTransactionAsync();
            AuditUserValidation.SetAuditUser(_db, userId);

            visit.VisitStatus = string.IsNullOrWhiteSpace(dto.VisitStatus) ? "Completed" : dto.VisitStatus.Trim();
            visit.CompletedAt = visit.VisitStatus == "Completed" ? DateTime.UtcNow : null;
            visit.BuyerInterest = dto.BuyerInterest?.Trim() ?? string.Empty;
            visit.Outcome = dto.Outcome?.Trim() ?? string.Empty;
            visit.FeedbackNotes = dto.FeedbackNotes?.Trim() ?? string.Empty;
            visit.NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime();

            var lead = await _db.Leads.FirstOrDefaultAsync(l => l.Id == visit.LeadId);
            if (lead != null && visit.VisitStatus == "Completed")
            {
                if (lead.Status is "New" or "Contacted" or "Qualified" or "Visit Scheduled")
                {
                    lead.Status = "Visit Done";
                }
                if (visit.NextFollowupAt.HasValue)
                {
                    lead.NextFollowupAt = visit.NextFollowupAt;
                }
            }

            if (visit.NextFollowupAt.HasValue)
            {
                await _db.FollowUpTasks.AddAsync(new FollowUpTask
                {
                    Title = $"Post-visit follow-up ({visit.VisitCode})",
                    Description = string.IsNullOrWhiteSpace(visit.FeedbackNotes) ? "Follow up after property site visit." : visit.FeedbackNotes,
                    TaskType = "Site Visit Follow-up",
                    Status = "Pending",
                    Priority = visit.BuyerInterest == "Hot" ? "High" : "Medium",
                    DueAt = visit.NextFollowupAt.Value,
                    AssigneeUserId = visit.AgentId ?? userId,
                    RelatedLeadId = visit.LeadId,
                    RelatedSiteVisitId = visit.Id,
                });
            }

            await _db.SaveChangesAsync();

            int? dealId = null;
            var dealCreated = false;
            if (string.Equals(visit.Outcome, "Positive", StringComparison.OrdinalIgnoreCase))
            {
                (dealId, dealCreated) = await EnsureDealFromPositiveOutcomeAsync(visit, lead, userId);
            }

            await tx.CommitAsync();

            var visitSummary = new
            {
                visit.Id,
                visit.VisitCode,
                visit.VisitStatus,
                visit.BuyerInterest,
                visit.Outcome,
                visit.LeadId,
                visit.PropertyId,
            };

            return Ok(new
            {
                visit.Id,
                visit.VisitCode,
                visit.VisitStatus,
                visit.BuyerInterest,
                visit.Outcome,
                siteVisit = visitSummary,
                dealId,
                dealCreated,
            });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.delete");
            if (err != null) return err;

            var visit = await _db.SiteVisits.FirstOrDefaultAsync(v => v.Id == id && v.IsActive);
            if (visit == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            visit.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        private async Task<(int DealId, bool DealCreated)> EnsureDealFromPositiveOutcomeAsync(
            SiteVisit visit,
            Lead? lead,
            int userId)
        {
            var existingDeal = await _db.Deals
                .FirstOrDefaultAsync(d =>
                    d.IsActive &&
                    d.Status != "Lost" &&
                    d.LeadId == visit.LeadId &&
                    d.PropertyId == visit.PropertyId);

            var actorName = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync() ?? "Advisor";

            if (existingDeal != null)
            {
                await _db.ActivityLogs.AddAsync(new ActivityLog
                {
                    EntityType = "deal",
                    EntityId = existingDeal.Id,
                    ActionType = "site_visit_positive",
                    ActorUserId = userId,
                    ActorName = actorName,
                    RelatedRecordType = "site_visit",
                    RelatedRecordId = visit.Id,
                    Message = $"Repeat positive site visit ({visit.VisitCode}) recorded by {actorName}.",
                    CreatedAt = DateTime.UtcNow,
                });
                await _db.SaveChangesAsync();
                return (existingDeal.Id, false);
            }

            var property = await _db.Properties.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == visit.PropertyId && p.IsActive);

            int? matchedContactId = null;
            if (lead != null && !string.IsNullOrWhiteSpace(lead.Mobile))
            {
                var mob = lead.Mobile.Trim();
                matchedContactId = await _db.Contacts.AsNoTracking()
                    .Where(c => c.IsActive && c.Mobile == mob)
                    .Select(c => (int?)c.Id)
                    .FirstOrDefaultAsync();
            }

            var ym = DateTime.UtcNow.ToString("yyyyMM");
            var prefix = $"BK-{ym}-";
            var count = await _db.Deals.CountAsync(d => d.DealNumber.StartsWith(prefix));
            var dealNumber = $"{prefix}{(count + 1):D4}";
            while (await _db.Deals.AnyAsync(d => d.DealNumber == dealNumber))
            {
                count++;
                dealNumber = $"{prefix}{(count + 1):D4}";
            }

            var buyerName = lead != null
                ? $"{lead.FirstName} {lead.LastName}".Trim()
                : "Buyer";
            if (string.IsNullOrWhiteSpace(buyerName)) buyerName = "Buyer";
            var propTitle = property?.Title?.Trim() ?? "Property";
            var agreedPrice = property?.AskingPrice ?? 0m;
            var commissionPercent = 2.0m;
            var commissionAmount = agreedPrice > 0 ? Math.Round(agreedPrice * (commissionPercent / 100m), 2) : 0m;

            var newDeal = new Deal
            {
                DealNumber = dealNumber,
                Title = $"{buyerName} - {propTitle}",
                LeadId = visit.LeadId,
                BuyerContactId = matchedContactId,
                PropertyId = visit.PropertyId,
                DealOwnerId = visit.AgentId ?? lead?.LeadOwnerId ?? userId,
                SourceSiteVisitId = visit.Id,
                AgreedPrice = agreedPrice,
                TokenAmount = 0m,
                TokenPaymentMode = string.Empty,
                CommissionPercent = commissionPercent,
                CommissionAmount = commissionAmount,
                CommissionStatus = "Pending",
                Status = "Discussion",
                Notes = $"Auto-created from positive site visit {visit.VisitCode}.",
                IsActive = true,
            };

            var defaultDocs = new[] { "KYC ID", "Token Receipt", "Allotment Letter", "Sale Agreement", "RERA Doc", "Index II" };
            foreach (var dt in defaultDocs)
            {
                newDeal.Documents.Add(new DealDocument
                {
                    DocumentType = dt,
                    Title = dt,
                    IsVerified = false,
                });
            }

            if (lead != null && !string.Equals(lead.Status, "Converted", StringComparison.OrdinalIgnoreCase))
            {
                lead.Status = "Negotiating";
            }

            await _db.Deals.AddAsync(newDeal);
            await _db.SaveChangesAsync();

            await _db.DealStageHistories.AddAsync(new DealStageHistory
            {
                DealId = newDeal.Id,
                PreviousStage = string.Empty,
                NewStage = "Discussion",
                ChangedByUserId = userId,
                ChangedAt = DateTime.UtcNow,
                Comment = "Auto-created from positive site visit",
            });
            await _db.SaveChangesAsync();

            return (newDeal.Id, true);
        }
    }
}
