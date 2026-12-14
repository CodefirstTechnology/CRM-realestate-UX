using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Hubs;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/auth")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly RealEstateDbContext _context;
        private readonly IRbacService _rbac;
        private readonly IHubContext<UserStatusHub> _hubContext;

        public AuthController(RealEstateDbContext context, IRbacService rbac, IHubContext<UserStatusHub> hubContext)
        {
            _context = context;
            _rbac = rbac;
            _hubContext = hubContext;
        }

        private async Task BroadcastUserStatusAsync(int userId, string email, bool isOnline, DateTime? lastActiveAt, DateTime? firstLoginAt)
        {
            try
            {
                await _hubContext.Clients.All.SendAsync("UserStatusChanged", new
                {
                    userId,
                    email,
                    isOnline,
                    lastActiveAt,
                    firstLoginAt
                });
            }
            catch { }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromQuery] int? userId, [FromBody] RegisterRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
                return BadRequest("Email and password are required.");

            if (userId is int auditUid && auditUid > 0)
            {
                var permErr = await RbacAuthorization.RequireAnyPermissionAsync(
                    _context, _rbac, auditUid, "users.create", "settings.manage");
                if (permErr != null) return permErr;
                AuditUserValidation.SetAuditUser(_context, auditUid);
            }

            var email = req.Email.Trim().ToLowerInvariant();
            if (await _context.Users.AnyAsync(u => u.Email.Trim().ToLower() == email))
                return Conflict("An account with this email already exists.");

            var roleId = req.RoleId;
            if (roleId is int rid && rid > 0)
            {
                if (!await _context.Roles.AnyAsync(r => r.Id == rid && r.IsActive))
                    return BadRequest($"Role id {rid} does not exist or is inactive.");
            }
            else
            {
                roleId = await _context.Roles.AsNoTracking()
                    .Where(r => r.IsActive && r.Name.ToLower() == "property advisor")
                    .Select(r => (int?)r.Id)
                    .FirstOrDefaultAsync();
            }

            var user = new User
            {
                FullName = req.FullName?.Trim() ?? string.Empty,
                Email = email,
                Phone = req.Phone?.Trim() ?? string.Empty,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
                RoleId = roleId,
                IsActive = true,
            };

            await _context.Users.AddAsync(user);
            await _context.SaveChangesAsync();
            await _context.Entry(user).Reference(u => u.Role).LoadAsync();
            return Ok(await ToSessionAsync(user));
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Email) || string.IsNullOrWhiteSpace(req.Password))
                return BadRequest("Email and password are required.");

            var email = req.Email.Trim().ToLowerInvariant();
            var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Email.Trim().ToLower() == email);
            bool passwordValid = false;
            if (user != null && !string.IsNullOrWhiteSpace(user.PasswordHash))
            {
                try
                {
                    passwordValid = BCrypt.Net.BCrypt.Verify(req.Password, user.PasswordHash);
                }
                catch
                {
                    passwordValid = false;
                }
            }
            if (user == null || !passwordValid)
                return Unauthorized("Invalid email or password.");

            if (!user.IsActive)
                return Unauthorized("Account is inactive.");

            var nowUtc = DateTime.UtcNow;
            user.IsOnline = true;
            user.LastActiveAt = nowUtc;
            if (user.FirstLoginAt == null || user.FirstLoginAt.Value.ToUniversalTime().Date < nowUtc.Date)
                user.FirstLoginAt = nowUtc;

            await _context.SaveChangesAsync();
            await BroadcastUserStatusAsync(user.Id, user.Email, true, user.LastActiveAt, user.FirstLoginAt);

            return Ok(await ToSessionAsync(user));
        }

        public class LogoutRequest
        {
            public int? UserId { get; set; }
            public string? Email { get; set; }
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromQuery] int? userId, [FromQuery] string? email, [FromBody] LogoutRequest? body)
        {
            int? targetId = userId ?? body?.UserId;
            string? targetEmail = !string.IsNullOrWhiteSpace(email) ? email : body?.Email;

            User? user = null;
            if (targetId is int uid && uid > 0)
                user = await _context.Users.FirstOrDefaultAsync(u => u.Id == uid);
            if (user == null && !string.IsNullOrWhiteSpace(targetEmail))
            {
                var clean = targetEmail.Trim().ToLowerInvariant();
                user = await _context.Users.FirstOrDefaultAsync(u => u.Email.Trim().ToLower() == clean);
            }

            if (user != null)
            {
                user.IsOnline = false;
                user.LastActiveAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await BroadcastUserStatusAsync(user.Id, user.Email, false, user.LastActiveAt, user.FirstLoginAt);
            }

            return Ok(new { message = "Logged out successfully." });
        }

        [HttpPost("heartbeat")]
        [HttpPost("activity")]
        public async Task<IActionResult> Heartbeat([FromQuery] int userId)
        {
            if (userId <= 0) return BadRequest("A valid user id is required.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive) return Unauthorized("Session invalid or user inactive.");

            var nowUtc = DateTime.UtcNow;
            user.IsOnline = true;
            user.LastActiveAt = nowUtc;
            if (user.FirstLoginAt == null || user.FirstLoginAt.Value.ToUniversalTime().Date < nowUtc.Date)
                user.FirstLoginAt = nowUtc;

            await _context.SaveChangesAsync();
            await BroadcastUserStatusAsync(user.Id, user.Email, true, user.LastActiveAt, user.FirstLoginAt);

            return Ok(new HeartbeatResponseDto
            {
                Ok = true,
                LastActiveAt = user.LastActiveAt,
                FirstLoginAt = user.FirstLoginAt,
                IsOnline = true,
            });
        }

        [HttpGet("users")]
        public async Task<IActionResult> GetAllUsers([FromQuery] int userId, [FromQuery] bool advisorsOnly = false)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(
                _context, _rbac, userId,
                "users.view", "settings.manage", "leads.assign", "deals.assign", "leads.view", "properties.view", "site_visits.view");
            if (err != null) return err;

            var cutoffOnline = DateTime.UtcNow.AddMinutes(-10);
            var query = _context.Users.AsNoTracking().Include(u => u.Role).AsQueryable();

            if (advisorsOnly)
            {
                query = query.Where(u =>
                    u.IsActive &&
                    u.RoleId != AdminUserValidation.AdminRoleId &&
                    (u.Role == null || u.Role.Name.ToLower() != "admin"));
            }

            var users = await query
                .OrderBy(u => u.FullName).ThenBy(u => u.Email)
                .Select(u => new UserListItemDto
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Email = u.Email,
                    Phone = u.Phone,
                    RoleId = u.RoleId,
                    Role = u.Role != null ? u.Role.Name : string.Empty,
                    AgencyId = u.AgencyId ?? 1,
                    AgencyName = string.IsNullOrWhiteSpace(u.AgencyName) ? "Vanik Ventures" : u.AgencyName,
                    ProfilePic = u.ProfilePic,
                    EmergencyContact = u.EmergencyContact ?? string.Empty,
                    Address = u.Address ?? string.Empty,
                    IsActive = u.IsActive,
                    IsDeleted = u.IsDeleted ?? !u.IsActive,
                    CreatedAt = u.CreatedAt,
                    LastActiveAt = u.LastActiveAt,
                    FirstLoginAt = u.FirstLoginAt,
                    IsOnline = u.IsOnline && u.LastActiveAt != null && u.LastActiveAt.Value >= cutoffOnline,
                })
                .ToListAsync();

            return Ok(users);
        }

        [HttpGet("profile")]
        public async Task<IActionResult> GetOwnProfile([FromQuery] int userId)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_context, userId);
            if (err != null) return err;

            var user = await _context.Users.AsNoTracking().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
            if (user == null) return NotFound();

            return Ok(await ToSessionAsync(user));
        }

        [HttpPut("profile")]
        public async Task<IActionResult> UpdateOwnProfile([FromQuery] int userId, [FromBody] UpdateProfileRequest req)
        {
            if (req == null) return BadRequest("Profile payload is required.");
            var err = await AuditUserValidation.ValidateAuditUserAsync(_context, userId);
            if (err != null) return err;

            AuditUserValidation.SetAuditUser(_context, userId);
            var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == userId && u.IsActive);
            if (user == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(req.FullName)) user.FullName = req.FullName.Trim();
            if (req.Phone != null) user.Phone = req.Phone.Trim();
            if (req.EmergencyContact != null) user.EmergencyContact = req.EmergencyContact.Trim();
            if (req.Address != null) user.Address = req.Address.Trim();
            if (req.ProfilePic != null) user.ProfilePic = req.ProfilePic.Trim();

            await _context.SaveChangesAsync();
            return Ok(await ToSessionAsync(user));
        }

        [HttpGet("users/{id:int}")]
        public async Task<IActionResult> GetUser(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_context, _rbac, userId, "users.view", "settings.manage");
            if (err != null && id != userId) return err;

            if (id != userId)
            {
                var auditErr = await AuditUserValidation.ValidateAuditUserAsync(_context, userId);
                if (auditErr != null) return auditErr;
            }

            var user = await _context.Users.AsNoTracking().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
            if (user == null) return NotFound();

            return Ok(await ToSessionAsync(user));
        }

        [HttpPut("users/{id:int}")]
        public async Task<IActionResult> UpdateUser(int id, [FromQuery] int userId, [FromBody] UpdateUserRequest req)
        {
            if (req == null) return BadRequest();
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_context, _rbac, userId, "users.edit", "settings.manage");
            if (err != null) return err;

            AuditUserValidation.SetAuditUser(_context, userId);
            var user = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
            if (user == null) return NotFound();

            if (!string.IsNullOrWhiteSpace(req.FullName)) user.FullName = req.FullName.Trim();
            if (req.Phone != null) user.Phone = req.Phone.Trim();
            if (req.IsActive.HasValue) user.IsActive = req.IsActive.Value;
            if (req.RoleId is int newRoleId && newRoleId > 0)
            {
                if (!await _context.Roles.AnyAsync(r => r.Id == newRoleId && r.IsActive))
                    return BadRequest($"Role id {newRoleId} does not exist or is inactive.");
                user.RoleId = newRoleId;
            }

            await _context.SaveChangesAsync();
            await _context.Entry(user).Reference(u => u.Role).LoadAsync();
            return Ok(await ToSessionAsync(user));
        }

        [HttpPost("change-password")]
        [HttpPut("change-password")]
        public async Task<IActionResult> ChangePassword([FromQuery] int userId, [FromBody] ChangePasswordRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.CurrentPassword) || string.IsNullOrWhiteSpace(req.NewPassword))
                return BadRequest("Current password and new password are required.");

            if (userId <= 0) return BadRequest("A valid acting user id is required.");
            if (req.NewPassword.Length < 6 || req.NewPassword.Length > 200)
                return BadRequest("New password must be between 6 and 200 characters.");

            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null || !user.IsActive) return Unauthorized("Session invalid.");
            if (!BCrypt.Net.BCrypt.Verify(req.CurrentPassword, user.PasswordHash))
                return Unauthorized("Incorrect current password.");

            AuditUserValidation.SetAuditUser(_context, userId);
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Password updated successfully." });
        }

        [HttpDelete("users/{id:int}")]
        public async Task<IActionResult> DeleteUser(int id, [FromQuery] int userId, [FromBody] DeleteUserRequest req)
        {
            if (req == null || string.IsNullOrWhiteSpace(req.Password))
                return BadRequest("Password is required to delete a user.");

            var permErr = await RbacAuthorization.RequireAnyPermissionAsync(_context, _rbac, userId, "users.delete", "settings.manage");
            if (permErr != null) return permErr;

            var actingUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
            if (actingUser == null || !actingUser.IsActive) return Unauthorized("Session invalid.");
            if (!BCrypt.Net.BCrypt.Verify(req.Password, actingUser.PasswordHash)) return Unauthorized("Incorrect password.");
            if (id == userId) return BadRequest("You cannot delete your own account.");

            var target = await _context.Users.Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == id);
            if (target == null) return NotFound();

            if (RbacAdminHelper.IsAdminRole(target.RoleId, target.Role?.Name))
            {
                var otherAdmins = await _context.Users.CountAsync(u => u.Id != id && u.IsActive && u.RoleId == target.RoleId);
                if (otherAdmins == 0) return BadRequest("Cannot delete the last active admin account.");
            }

            AuditUserValidation.SetAuditUser(_context, userId);
            _context.Users.Remove(target);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private async Task<UserSessionDto> ToSessionAsync(User u)
        {
            var perms = await _rbac.GetUserPermissionsAsync(u.Id);
            var isOnline = u.IsOnline && u.LastActiveAt != null && (DateTime.UtcNow - u.LastActiveAt.Value).TotalMinutes <= 10;
            return new UserSessionDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                Phone = u.Phone,
                RoleId = u.RoleId,
                Role = u.Role?.Name ?? string.Empty,
                Token = Convert.ToBase64String(Guid.NewGuid().ToByteArray())[..22],
                AgencyId = u.AgencyId ?? 1,
                AgencyName = string.IsNullOrWhiteSpace(u.AgencyName) ? "Vanik Ventures" : u.AgencyName,
                ReferralCode = u.ReferralCode,
                ProfilePic = u.ProfilePic,
                EmergencyContact = u.EmergencyContact ?? string.Empty,
                Address = u.Address ?? string.Empty,
                IsDeleted = u.IsDeleted ?? !u.IsActive,
                Permissions = perms,
                LastActiveAt = u.LastActiveAt,
                FirstLoginAt = u.FirstLoginAt,
                IsOnline = isOnline,
            };
        }
    }
}
