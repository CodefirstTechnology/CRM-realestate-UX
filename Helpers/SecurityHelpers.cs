using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Helpers
{
    public static class AuditUserValidation
    {
        public static async Task<IActionResult?> ValidateAuditUserAsync(RealEstateDbContext db, int userId)
        {
            if (userId <= 0)
            {
                return new BadRequestObjectResult("userId must be a positive integer.");
            }

            if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.IsActive))
            {
                return new BadRequestObjectResult($"User id {userId} does not exist or is inactive.");
            }

            return null;
        }

        public static void SetAuditUser(RealEstateDbContext db, int userId) => db.AuditUserId = userId;
    }

    public static class ApiForbiddenResult
    {
        public static ObjectResult Create(
            string message = "You do not have permission to perform this action.",
            object? details = null)
        {
            return new ObjectResult(new { message, details })
            {
                StatusCode = StatusCodes.Status403Forbidden,
            };
        }
    }

    public static class RbacAdminHelper
    {
        public static bool IsAdminRoleName(string? roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName)) return false;
            var n = roleName.Trim().ToLowerInvariant();
            return n == "admin" || n == "administrator" || n.Contains("super admin") || n.Contains("superadmin");
        }

        public static bool IsAdminRole(int? roleId, string? roleName)
        {
            if (roleId == AdminUserValidation.AdminRoleId) return true;
            return IsAdminRoleName(roleName);
        }
    }

    public static class AdminUserValidation
    {
        public const int AdminRoleId = 2;

        public static async Task<IActionResult?> ValidateAdminUserAsync(
            RealEstateDbContext db,
            int userId,
            IRbacService? rbac = null)
        {
            var auditErr = await AuditUserValidation.ValidateAuditUserAsync(db, userId);
            if (auditErr != null) return auditErr;

            if (rbac != null && await rbac.IsAdminUserAsync(userId)) return null;

            var roleRow = await db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.RoleId, RoleName = u.Role != null ? u.Role.Name : string.Empty })
                .FirstOrDefaultAsync();

            if (RbacAdminHelper.IsAdminRole(roleRow?.RoleId, roleRow?.RoleName)) return null;
            return ApiForbiddenResult.Create();
        }
    }

    public static class RbacAuthorization
    {
        public static async Task<IActionResult?> RequirePermissionAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            string permissionCode,
            ILogger? logger = null)
        {
            return await RequireAnyPermissionAsync(db, rbac, userId, logger, permissionCode);
        }

        public static async Task<IActionResult?> RequireAnyPermissionAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            ILogger? logger,
            params string[] permissionCodes)
        {
            var auditErr = await AuditUserValidation.ValidateAuditUserAsync(db, userId);
            if (auditErr != null) return auditErr;

            foreach (var code in permissionCodes)
            {
                if (await rbac.HasPermissionAsync(userId, code))
                {
                    return null;
                }
            }

            var diagnostic = await rbac.GetAccessDiagnosticAsync(userId);
            logger?.LogWarning(
                "RBAC denied UserId={UserId} RoleId={RoleId} Role={RoleName} Required=[{Required}]",
                diagnostic.UserId, diagnostic.RoleId, diagnostic.RoleName, string.Join(", ", permissionCodes));

            return ApiForbiddenResult.Create(
                "You do not have permission to perform this action.",
                new
                {
                    userId = diagnostic.UserId,
                    roleId = diagnostic.RoleId,
                    roleName = diagnostic.RoleName,
                    isAdminUser = diagnostic.IsAdminUser,
                    requiredPermissions = permissionCodes,
                    actualPermissions = diagnostic.PermissionCodes,
                });
        }

        public static Task<IActionResult?> RequireAnyPermissionAsync(
            RealEstateDbContext db,
            IRbacService rbac,
            int userId,
            params string[] permissionCodes)
        {
            return RequireAnyPermissionAsync(db, rbac, userId, null, permissionCodes);
        }
    }
}
