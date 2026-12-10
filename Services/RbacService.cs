using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public interface IRbacService
    {
        Task<IReadOnlyList<UserPermissionDto>> GetUserPermissionsAsync(int userId);
        Task<bool> HasPermissionAsync(int userId, string permissionCode);
        Task<AccessScope?> GetModuleAccessScopeAsync(int userId, string module);
        Task<bool> CanViewAllRecordsAsync(int userId);
        Task<bool> CanManageRbacAsync(int userId);
        Task<bool> IsAdminUserAsync(int userId);
        Task<RbacAccessDiagnosticDto> GetAccessDiagnosticAsync(int userId);
    }

    public class RbacService : IRbacService
    {
        private readonly RealEstateDbContext _db;

        public RbacService(RealEstateDbContext db)
        {
            _db = db;
        }

        public async Task<RbacAccessDiagnosticDto> GetAccessDiagnosticAsync(int userId)
        {
            var row = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.RoleId, RoleName = u.Role != null ? u.Role.Name : string.Empty })
                .FirstOrDefaultAsync();

            var perms = await GetUserPermissionsAsync(userId);
            var isAdmin = await IsAdminUserAsync(userId);

            return new RbacAccessDiagnosticDto
            {
                UserId = userId,
                RoleId = row?.RoleId,
                RoleName = row?.RoleName ?? string.Empty,
                IsAdminUser = isAdmin,
                PermissionCodes = perms.Select(p => p.Code).OrderBy(c => c).ToList(),
            };
        }

        public async Task<bool> IsAdminUserAsync(int userId)
        {
            var row = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId && u.IsActive)
                .Select(u => new { u.RoleId, RoleName = u.Role != null ? u.Role.Name : string.Empty })
                .FirstOrDefaultAsync();

            if (row == null) return false;
            if (RbacAdminHelper.IsAdminRole(row.RoleId, row.RoleName)) return true;
            if (row.RoleId == null) return false;

            return await _db.RolePermissions.AsNoTracking()
                .Where(rp => rp.RoleId == row.RoleId)
                .Join(_db.Permissions.AsNoTracking(), rp => rp.PermissionId, p => p.Id, (_, p) => p.Code)
                .AnyAsync(c => c == "settings.manage" || c == "roles.manage");
        }

        public async Task<IReadOnlyList<UserPermissionDto>> GetUserPermissionsAsync(int userId)
        {
            var userRow = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId && u.IsActive)
                .Select(u => new { u.RoleId, RoleName = u.Role != null ? u.Role.Name : string.Empty })
                .FirstOrDefaultAsync();

            if (userRow?.RoleId == null) return Array.Empty<UserPermissionDto>();

            var roleId = userRow.RoleId.Value;
            var perms = await _db.RolePermissions.AsNoTracking()
                .Where(rp => rp.RoleId == roleId)
                .Join(_db.Permissions.AsNoTracking(), rp => rp.PermissionId, p => p.Id,
                    (rp, p) => new UserPermissionDto
                    {
                        Code = p.Code,
                        Module = p.Module,
                        Action = p.Action,
                        AccessScope = rp.AccessScope,
                    })
                .ToListAsync();

            if (perms.Count == 0 && RbacAdminHelper.IsAdminRole(roleId, userRow.RoleName))
            {
                return await _db.Permissions.AsNoTracking()
                    .Select(p => new UserPermissionDto
                    {
                        Code = p.Code,
                        Module = p.Module,
                        Action = p.Action,
                        AccessScope = AccessScope.All,
                    })
                    .ToListAsync();
            }

            return perms;
        }

        public async Task<bool> HasPermissionAsync(int userId, string permissionCode)
        {
            if (string.IsNullOrWhiteSpace(permissionCode)) return false;
            var perms = await GetUserPermissionsAsync(userId);
            return perms.Any(p => string.Equals(p.Code, permissionCode.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        public async Task<AccessScope?> GetModuleAccessScopeAsync(int userId, string module)
        {
            if (string.IsNullOrWhiteSpace(module)) return null;
            if (await IsAdminUserAsync(userId)) return AccessScope.All;

            var mod = module.Trim().ToLowerInvariant();
            var perms = await GetUserPermissionsAsync(userId);
            return perms
                .Where(p => string.Equals(p.Module, mod, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(p.Action, "view", StringComparison.OrdinalIgnoreCase))
                .Select(p => (AccessScope?)p.AccessScope)
                .DefaultIfEmpty()
                .Max();
        }

        public async Task<bool> CanViewAllRecordsAsync(int userId)
        {
            if (await IsAdminUserAsync(userId)) return true;
            if (await HasPermissionAsync(userId, "settings.manage")) return true;
            var perms = await GetUserPermissionsAsync(userId);
            return perms.Any(p => p.AccessScope == AccessScope.All);
        }

        public async Task<bool> CanManageRbacAsync(int userId)
        {
            return await HasPermissionAsync(userId, "roles.manage")
                || await HasPermissionAsync(userId, "settings.manage");
        }
    }
}
