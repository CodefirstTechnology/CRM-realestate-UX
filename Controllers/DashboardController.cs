using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.Helpers;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/dashboard")]
    [ApiController]
    public class DashboardController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public DashboardController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary([FromQuery] int userId)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;

            var (_, todayStart, todayEnd) = IstDateWindowHelper.ResolveDayWindowUtc(null);
            var (weekStart, weekEnd) = IstDateWindowHelper.GetCurrentWeekWindowUtc();

            var availableProperties = await _db.Properties.AsNoTracking()
                .CountAsync(p => p.IsActive && p.Status == "Available");

            var leadsQuery = await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(
                _db, _rbac, userId, _db.Leads.AsNoTracking().Where(l => l.IsActive));

            var activeBuyerLeads = await leadsQuery
                .CountAsync(l => l.Status != "Converted" && l.Status != "Lost");

            var visitsQuery = await RbacRecordScopeHelper.ApplySiteVisitScopeAsync(
                _db, _rbac, userId, _db.SiteVisits.AsNoTracking().Where(v => v.IsActive));

            var siteVisitsThisWeek = await visitsQuery
                .CountAsync(v => v.ScheduledAt >= weekStart && v.ScheduledAt < weekEnd && v.VisitStatus != "Cancelled");

            var todaysSiteVisitsCount = await visitsQuery
                .CountAsync(v => v.ScheduledAt >= todayStart && v.ScheduledAt < todayEnd && v.VisitStatus != "Cancelled");

            var dealsQuery = await RbacRecordScopeHelper.ApplyDealOwnerScopeAsync(
                _db, _rbac, userId, _db.Deals.AsNoTracking().Where(d => d.IsActive));

            var activeDeals = await dealsQuery
                .Where(d => d.Status != "Lost")
                .Select(d => new { d.AgreedPrice, d.CommissionAmount, d.Status })
                .ToListAsync();

            var bookedDealValue = activeDeals.Sum(d => d.AgreedPrice);
            var totalCommission = activeDeals.Sum(d => d.CommissionAmount);
            var bookedDealsCount = activeDeals.Count;

            // Lead source breakdown
            var leadSourceBreakdown = await leadsQuery
                .GroupBy(l => l.LeadSource)
                .Select(g => new { source = string.IsNullOrEmpty(g.Key) ? "Manual" : g.Key, count = g.Count() })
                .OrderByDescending(x => x.count)
                .ToListAsync();

            // Today's scheduled site visits
            var todaysVisits = await visitsQuery
                .Include(v => v.Lead)
                .Include(v => v.Property)
                .Include(v => v.Agent)
                .Where(v => v.ScheduledAt >= todayStart && v.ScheduledAt < todayEnd && v.VisitStatus != "Cancelled")
                .OrderBy(v => v.ScheduledAt)
                .Take(10)
                .Select(v => new
                {
                    v.Id,
                    v.VisitCode,
                    v.ScheduledAt,
                    v.VisitStatus,
                    v.PickupRequired,
                    leadId = v.LeadId,
                    leadName = (v.Lead.FirstName + " " + v.Lead.LastName).Trim(),
                    leadMobile = v.Lead.Mobile,
                    propertyId = v.PropertyId,
                    propertyTitle = v.Property.Title,
                    locality = v.Property.Locality,
                    agentName = v.Agent != null ? v.Agent.FullName : "Unassigned",
                })
                .ToListAsync();

            // Overdue follow-ups
            var nowUtc = DateTime.UtcNow;
            var isAdmin = await _rbac.IsAdminUserAsync(userId);
            var overdueQuery = _db.FollowUpTasks.AsNoTracking()
                .Include(t => t.AssigneeUser)
                .Include(t => t.RelatedLead)
                .Where(t => t.IsActive && t.Status != "Completed" && t.Status != "Cancelled" && t.DueAt < nowUtc);
            if (!isAdmin)
            {
                overdueQuery = overdueQuery.Where(t => t.AssigneeUserId == userId || t.CreatedBy == userId);
            }

            var overdueFollowUps = await overdueQuery
                .OrderBy(t => t.DueAt)
                .Take(10)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.TaskType,
                    t.Priority,
                    t.DueAt,
                    t.RelatedLeadId,
                    t.RelatedSiteVisitId,
                    t.RelatedDealId,
                    leadName = t.RelatedLead != null ? (t.RelatedLead.FirstName + " " + t.RelatedLead.LastName).Trim() : null,
                    assigneeName = t.AssigneeUser != null ? t.AssigneeUser.FullName : "Unassigned",
                })
                .ToListAsync();

            // Agent performance summary
            var agents = await _db.Users.AsNoTracking()
                .Include(u => u.Role)
                .Where(u => u.IsActive)
                .Select(u => new { u.Id, u.FullName, RoleName = u.Role != null ? u.Role.Name : "" })
                .ToListAsync();

            var leadCountsByOwner = await _db.Leads.AsNoTracking()
                .Where(l => l.IsActive && l.LeadOwnerId != null)
                .GroupBy(l => l.LeadOwnerId!.Value)
                .Select(g => new { UserId = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Total);

            var visitCountsByAgent = await _db.SiteVisits.AsNoTracking()
                .Where(v => v.IsActive && v.AgentId != null && v.VisitStatus == "Completed")
                .GroupBy(v => v.AgentId!.Value)
                .Select(g => new { UserId = g.Key, Total = g.Count() })
                .ToDictionaryAsync(x => x.UserId, x => x.Total);

            var dealStatsByOwner = await _db.Deals.AsNoTracking()
                .Where(d => d.IsActive && d.DealOwnerId != null && d.Status != "Lost")
                .GroupBy(d => d.DealOwnerId!.Value)
                .Select(g => new { UserId = g.Key, Count = g.Count(), Commission = g.Sum(x => x.CommissionAmount), Value = g.Sum(x => x.AgreedPrice) })
                .ToDictionaryAsync(x => x.UserId);

            var agentPerformance = agents.Select(a =>
            {
                leadCountsByOwner.TryGetValue(a.Id, out var lc);
                visitCountsByAgent.TryGetValue(a.Id, out var vc);
                dealStatsByOwner.TryGetValue(a.Id, out var ds);
                return new
                {
                    userId = a.Id,
                    fullName = a.FullName,
                    role = a.RoleName,
                    leadsCount = lc,
                    visitsCompleted = vc,
                    dealsCount = ds?.Count ?? 0,
                    dealValue = ds?.Value ?? 0m,
                    commission = ds?.Commission ?? 0m,
                };
            }).OrderByDescending(x => x.dealValue).ThenByDescending(x => x.leadsCount).ToList();

            return Ok(new
            {
                kpis = new
                {
                    availableProperties,
                    activeBuyerLeads,
                    siteVisitsThisWeek,
                    todaysSiteVisitsCount,
                    bookedDealsCount,
                    bookedDealValue,
                    totalCommission,
                },
                leadSourceBreakdown,
                todaysVisits,
                overdueFollowUps,
                agentPerformance,
            });
        }

        [HttpGet("site-visits-by-date")]
        public async Task<IActionResult> GetSiteVisitsByDate([FromQuery] int userId, [FromQuery] string? date = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "site_visits.view");
            if (err != null) return err;

            var (targetDate, startUtc, endUtc) = IstDateWindowHelper.ResolveDayWindowUtc(date);

            var visitsQuery = await RbacRecordScopeHelper.ApplySiteVisitScopeAsync(
                _db, _rbac, userId, _db.SiteVisits.AsNoTracking().Where(v => v.IsActive));

            var visits = await visitsQuery
                .Include(v => v.Lead)
                .Include(v => v.Property)
                .Include(v => v.Agent)
                .Where(v => v.ScheduledAt >= startUtc && v.ScheduledAt < endUtc && v.VisitStatus != "Cancelled")
                .OrderBy(v => v.ScheduledAt)
                .Select(v => new
                {
                    v.Id,
                    v.VisitCode,
                    v.ScheduledAt,
                    v.VisitStatus,
                    v.PickupRequired,
                    v.BuyerInterest,
                    v.FeedbackNotes,
                    v.LeadId,
                    buyerName = (v.Lead.FirstName + " " + v.Lead.LastName).Trim(),
                    buyerMobile = v.Lead.Mobile,
                    buyerEmail = v.Lead.Email,
                    budgetMin = v.Lead.BudgetMin,
                    budgetMax = v.Lead.BudgetMax,
                    preferredBhk = v.Lead.PreferredBhk,
                    leadSource = v.Lead.LeadSource,
                    v.PropertyId,
                    propertyCode = v.Property.PropertyCode,
                    propertyTitle = v.Property.Title,
                    propertyLocality = v.Property.Locality,
                    advisorName = v.Agent != null ? v.Agent.FullName : "Unassigned",
                })
                .ToListAsync();

            var scheduledCount = visits.Count(v => v.VisitStatus == "Scheduled" || v.VisitStatus == "Rescheduled");
            var completedCount = visits.Count(v => v.VisitStatus == "Completed");

            return Ok(new
            {
                date = targetDate.ToString("yyyy-MM-dd"),
                totalCount = visits.Count,
                scheduledCount,
                completedCount,
                visits,
            });
        }
    }
}
