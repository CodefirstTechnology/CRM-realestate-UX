using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.Models;

namespace RealEstateCRM.Helpers
{
    public static class RbacSeed
    {
        public static async Task EnsureAsync(RealEstateDbContext db, ILogger logger, CancellationToken ct = default)
        {
            try
            {
                await EnsurePermissionsAsync(db, ct);
                await EnsureDefaultRolesAsync(db, ct);
                await EnsureAdminRolePermissionsAsync(db, logger, ct);
                await EnsureNonAdminDefaultPermissionsAsync(db, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "RBAC seed could not complete.");
            }
        }

        private static async Task EnsurePermissionsAsync(RealEstateDbContext db, CancellationToken ct)
        {
            var seeds = new (string Module, string Action, string Code, string Description)[]
            {
                ("properties", "view", "properties.view", "View properties inventory"),
                ("properties", "create", "properties.create", "Create properties"),
                ("properties", "edit", "properties.edit", "Edit properties"),
                ("properties", "delete", "properties.delete", "Delete properties"),
                ("leads", "view", "leads.view", "View buyer leads"),
                ("leads", "create", "leads.create", "Create buyer leads"),
                ("leads", "edit", "leads.edit", "Edit buyer leads"),
                ("leads", "delete", "leads.delete", "Delete buyer leads"),
                ("leads", "assign", "leads.assign", "Assign buyer leads"),
                ("leads", "self_assign", "leads.self_assign", "Self-assign lead owner"),
                ("leads", "import", "leads.import", "Import leads"),
                ("leads", "export", "leads.export", "Export leads"),
                ("site_visits", "view", "site_visits.view", "View site visits"),
                ("site_visits", "create", "site_visits.create", "Schedule site visits"),
                ("site_visits", "edit", "site_visits.edit", "Update / complete site visits"),
                ("site_visits", "delete", "site_visits.delete", "Delete site visits"),
                ("deals", "view", "deals.view", "View deals and bookings"),
                ("deals", "create", "deals.create", "Create bookings"),
                ("deals", "edit", "deals.edit", "Edit bookings"),
                ("deals", "delete", "deals.delete", "Delete bookings"),
                ("deals", "assign", "deals.assign", "Assign deal owner"),
                ("deals", "self_assign", "deals.self_assign", "Self-assign deal owner"),
                ("deals", "change_status", "deals.change_status", "Change booking stage"),
                ("deals", "reopen", "deals.reopen", "Reopen closed or lost deals"),
                ("deals", "export", "deals.export", "Export deals"),
                ("contacts", "view", "contacts.view", "View contacts"),
                ("contacts", "create", "contacts.create", "Create contacts"),
                ("contacts", "edit", "contacts.edit", "Edit contacts"),
                ("contacts", "delete", "contacts.delete", "Delete contacts"),
                ("contacts", "import", "contacts.import", "Import contacts"),
                ("tasks", "view", "tasks.view", "View follow-ups and tasks"),
                ("tasks", "create", "tasks.create", "Create follow-ups and tasks"),
                ("tasks", "edit", "tasks.edit", "Edit follow-ups and tasks"),
                ("tasks", "delete", "tasks.delete", "Delete follow-ups and tasks"),
                ("notes", "view", "notes.view", "View notes"),
                ("notes", "create", "notes.create", "Create notes"),
                ("notes", "edit", "notes.edit", "Edit notes"),
                ("notes", "delete", "notes.delete", "Delete notes"),
                ("users", "view", "users.view", "View users"),
                ("users", "create", "users.create", "Create users"),
                ("users", "edit", "users.edit", "Edit users"),
                ("users", "delete", "users.delete", "Delete users"),
                ("settings", "view", "settings.view", "View settings"),
                ("settings", "manage", "settings.manage", "Manage agency settings"),
                ("roles", "view", "roles.view", "View roles"),
                ("roles", "manage", "roles.manage", "Manage roles and permissions"),
            };

            foreach (var s in seeds)
            {
                if (await db.Permissions.AnyAsync(p => p.Code == s.Code, ct)) continue;
                await db.Permissions.AddAsync(new Permission
                {
                    Module = s.Module,
                    Action = s.Action,
                    Code = s.Code,
                    Description = s.Description,
                    CreatedAt = DateTime.UtcNow,
                }, ct);
            }

            await db.SaveChangesAsync(ct);
        }

        private static async Task EnsureDefaultRolesAsync(RealEstateDbContext db, CancellationToken ct)
        {
            // Keep Property Advisor first (id=1) and Admin second (id=2) to align with ROLE_ID_ADMIN = 2
            var roleSpecs = new (string Name, string Description)[]
            {
                ("Property Advisor", "Handles buyer leads, property inventory, site visits, and bookings."),
                ("Admin", "Full agency administrator with access to all modules and settings."),
                ("Sales Manager", "Manages team leads, site visits, bookings, and pipeline performance."),
                ("Telecaller", "Qualifies incoming buyer inquiries and schedules initial follow-ups."),
            };

            foreach (var (name, desc) in roleSpecs)
            {
                if (!await db.Roles.AnyAsync(r => r.Name.ToLower() == name.ToLower(), ct))
                {
                    await db.Roles.AddAsync(new Role
                    {
                        Name = name,
                        Description = desc,
                        IsActive = true,
                    }, ct);
                    await db.SaveChangesAsync(ct);
                }
            }
        }

        private static async Task EnsureAdminRolePermissionsAsync(RealEstateDbContext db, ILogger logger, CancellationToken ct)
        {
            var adminRoles = await db.Roles.AsNoTracking()
                .Where(r => r.IsActive && (r.Id == AdminUserValidation.AdminRoleId || r.Name.ToLower() == "admin"))
                .Select(r => r.Id)
                .ToListAsync(ct);

            var allPermIds = await db.Permissions.AsNoTracking().Select(p => p.Id).ToListAsync(ct);
            foreach (var roleId in adminRoles)
            {
                var existing = await db.RolePermissions.Where(rp => rp.RoleId == roleId).Select(rp => rp.PermissionId).ToListAsync(ct);
                var missing = allPermIds.Except(existing).ToList();
                if (missing.Count == 0) continue;

                foreach (var pid in missing)
                {
                    await db.RolePermissions.AddAsync(new RolePermission
                    {
                        RoleId = roleId,
                        PermissionId = pid,
                        AccessScope = AccessScope.All,
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
                logger.LogInformation("RBAC seed: added {Count} permission(s) to Admin role {RoleId}.", missing.Count, roleId);
            }
        }

        private static async Task EnsureNonAdminDefaultPermissionsAsync(RealEstateDbContext db, CancellationToken ct)
        {
            var allPerms = await db.Permissions.AsNoTracking().ToListAsync(ct);

            var managerRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == "Sales Manager", ct);
            if (managerRole != null)
            {
                if (!await db.RolePermissions.AnyAsync(rp => rp.RoleId == managerRole.Id, ct))
                {
                    foreach (var p in allPerms.Where(p => p.Module != "roles" && p.Code != "settings.manage" && p.Code != "users.delete"))
                    {
                        await db.RolePermissions.AddAsync(new RolePermission
                        {
                            RoleId = managerRole.Id,
                            PermissionId = p.Id,
                            AccessScope = AccessScope.All,
                        }, ct);
                    }
                    await db.SaveChangesAsync(ct);
                }
                else
                {
                    var reopenPerm = allPerms.FirstOrDefault(p => p.Code == "deals.reopen");
                    if (reopenPerm != null && !await db.RolePermissions.AnyAsync(rp => rp.RoleId == managerRole.Id && rp.PermissionId == reopenPerm.Id, ct))
                    {
                        await db.RolePermissions.AddAsync(new RolePermission
                        {
                            RoleId = managerRole.Id,
                            PermissionId = reopenPerm.Id,
                            AccessScope = AccessScope.All,
                        }, ct);
                        await db.SaveChangesAsync(ct);
                    }
                }
            }

            var advisorRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == "Property Advisor", ct);
            if (advisorRole != null && !await db.RolePermissions.AnyAsync(rp => rp.RoleId == advisorRole.Id, ct))
            {
                var allowed = new[]
                {
                    "properties.view", "properties.create", "properties.edit",
                    "leads.view", "leads.create", "leads.edit", "leads.self_assign",
                    "site_visits.view", "site_visits.create", "site_visits.edit",
                    "deals.view", "deals.create", "deals.edit", "deals.change_status", "deals.self_assign",
                    "contacts.view", "contacts.create", "contacts.edit",
                    "tasks.view", "tasks.create", "tasks.edit",
                    "notes.view", "notes.create", "notes.edit",
                    "users.view", "settings.view"
                };
                foreach (var p in allPerms.Where(p => allowed.Contains(p.Code)))
                {
                    await db.RolePermissions.AddAsync(new RolePermission
                    {
                        RoleId = advisorRole.Id,
                        PermissionId = p.Id,
                        AccessScope = p.Module == "properties" ? AccessScope.All : AccessScope.Own,
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }

            var telecallerRole = await db.Roles.FirstOrDefaultAsync(r => r.Name == "Telecaller", ct);
            if (telecallerRole != null && !await db.RolePermissions.AnyAsync(rp => rp.RoleId == telecallerRole.Id, ct))
            {
                var allowed = new[]
                {
                    "properties.view",
                    "leads.view", "leads.create", "leads.edit", "leads.self_assign",
                    "site_visits.view", "site_visits.create",
                    "contacts.view", "contacts.create",
                    "tasks.view", "tasks.create", "tasks.edit",
                    "notes.view", "notes.create",
                    "users.view"
                };
                foreach (var p in allPerms.Where(p => allowed.Contains(p.Code)))
                {
                    await db.RolePermissions.AddAsync(new RolePermission
                    {
                        RoleId = telecallerRole.Id,
                        PermissionId = p.Id,
                        AccessScope = AccessScope.Own,
                    }, ct);
                }
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
