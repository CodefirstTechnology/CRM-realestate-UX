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
                FeedbackNotes = dto.FeedbackNotes?.Trim() ?? string.Empty,
                NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime(),
                IsActive = true,
            };

            await _db.SiteVisits.AddAsync(visit);

            // Auto-update lead status to Visit Scheduled if currently New/Contacted/Qualified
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
            return Ok(new { visit.Id, visit.VisitCode, visit.VisitStatus });
        }

        [HttpPost("{id:int}/complete")]
        public async Task<IActionResult> CompleteAndLogFeedback(int id, [FromQuery] int userId, [FromBody] CompleteSiteVisitDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.edit");
            if (err != null) return err;

            var visit = await _db.SiteVisits.FirstOrDefaultAsync(v => v.Id == id && v.IsActive);
            if (visit == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            visit.VisitStatus = string.IsNullOrWhiteSpace(dto.VisitStatus) ? "Completed" : dto.VisitStatus.Trim();
            visit.CompletedAt = visit.VisitStatus == "Completed" ? DateTime.UtcNow : null;
            visit.BuyerInterest = dto.BuyerInterest?.Trim() ?? string.Empty;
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
            return Ok(new { visit.Id, visit.VisitCode, visit.VisitStatus, visit.BuyerInterest });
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
    }
}
