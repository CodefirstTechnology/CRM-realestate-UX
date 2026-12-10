using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Helpers
{
    public static class RbacRecordScopeHelper
    {
        public static async Task<IQueryable<Lead>> ApplyLeadOwnerScopeAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            IQueryable<Lead> query)
        {
            if (await rbac.IsAdminUserAsync(userId)) return query;
            var scope = await rbac.GetModuleAccessScopeAsync(userId, "leads");
            if (scope is null or AccessScope.All) return query;
            if (scope == AccessScope.Own) return query.Where(l => l.LeadOwnerId == userId || l.CreatedBy == userId);

            var roleId = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.RoleId).FirstOrDefaultAsync();
            if (roleId == null) return query.Where(l => l.LeadOwnerId == userId);
            var teamIds = db.Users.AsNoTracking().Where(u => u.IsActive && u.RoleId == roleId).Select(u => u.Id);
            return query.Where(l => l.LeadOwnerId != null && teamIds.Contains(l.LeadOwnerId.Value));
        }

        public static async Task<IQueryable<Deal>> ApplyDealOwnerScopeAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            IQueryable<Deal> query)
        {
            if (await rbac.IsAdminUserAsync(userId)) return query;
            var scope = await rbac.GetModuleAccessScopeAsync(userId, "deals");
            if (scope is null or AccessScope.All) return query;
            if (scope == AccessScope.Own) return query.Where(d => d.DealOwnerId == userId || d.CreatedBy == userId);

            var roleId = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.RoleId).FirstOrDefaultAsync();
            if (roleId == null) return query.Where(d => d.DealOwnerId == userId);
            var teamIds = db.Users.AsNoTracking().Where(u => u.IsActive && u.RoleId == roleId).Select(u => u.Id);
            return query.Where(d => d.DealOwnerId != null && teamIds.Contains(d.DealOwnerId.Value));
        }

        public static async Task<IQueryable<SiteVisit>> ApplySiteVisitScopeAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            IQueryable<SiteVisit> query)
        {
            if (await rbac.IsAdminUserAsync(userId)) return query;
            var scope = await rbac.GetModuleAccessScopeAsync(userId, "site_visits");
            if (scope is null or AccessScope.All) return query;
            if (scope == AccessScope.Own) return query.Where(v => v.AgentId == userId || v.CreatedBy == userId);

            var roleId = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.RoleId).FirstOrDefaultAsync();
            if (roleId == null) return query.Where(v => v.AgentId == userId);
            var teamIds = db.Users.AsNoTracking().Where(u => u.IsActive && u.RoleId == roleId).Select(u => u.Id);
            return query.Where(v => v.AgentId != null && teamIds.Contains(v.AgentId.Value));
        }
    }
}
