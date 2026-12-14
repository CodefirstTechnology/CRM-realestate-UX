using RealEstateCRM.Models;

namespace RealEstateCRM.DTO
{
    public class RegisterRequest
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public int? RoleId { get; set; }
    }

    public class LoginRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class DeleteUserRequest
    {
        public string Password { get; set; } = string.Empty;
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class UpdateUserRequest
    {
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public int? RoleId { get; set; }
        public bool? IsActive { get; set; }
    }

    public class UpdateProfileRequest
    {
        public string? FullName { get; set; }
        public string? Phone { get; set; }
        public string? EmergencyContact { get; set; }
        public string? Address { get; set; }
        public string? ProfilePic { get; set; }
    }

    public class UserSessionDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public int? RoleId { get; set; }
        public string Role { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public int? AgencyId { get; set; } = 1;
        public string AgencyName { get; set; } = "Vanik Ventures";
        public string? ReferralCode { get; set; }
        public string? ProfilePic { get; set; }
        public string EmergencyContact { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public bool IsDeleted { get; set; }
        public IReadOnlyList<UserPermissionDto> Permissions { get; set; } = Array.Empty<UserPermissionDto>();
        public DateTime? LastActiveAt { get; set; }
        public DateTime? FirstLoginAt { get; set; }
        public bool IsOnline { get; set; }
    }

    public class UserListItemDto
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public int? RoleId { get; set; }
        public string Role { get; set; } = string.Empty;
        public int? AgencyId { get; set; } = 1;
        public string AgencyName { get; set; } = "Vanik Ventures";
        public string? ProfilePic { get; set; }
        public string EmergencyContact { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool IsDeleted { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastActiveAt { get; set; }
        public DateTime? FirstLoginAt { get; set; }
        public bool IsOnline { get; set; }
    }

    public class HeartbeatResponseDto
    {
        public bool Ok { get; set; } = true;
        public DateTime? LastActiveAt { get; set; }
        public DateTime? FirstLoginAt { get; set; }
        public bool IsOnline { get; set; } = true;
    }

    public class PermissionDto
    {
        public int Id { get; set; }
        public string Module { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public class RolePermissionAssignmentDto
    {
        public int PermissionId { get; set; }
        public string Code { get; set; } = string.Empty;
        public AccessScope AccessScope { get; set; }
    }

    public class RoleListItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int AssignedUserCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class RoleDetailDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int AssignedUserCount { get; set; }
        public IReadOnlyList<RolePermissionAssignmentDto> Permissions { get; set; } = Array.Empty<RolePermissionAssignmentDto>();
    }

    public class RoleUpsertDto
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class RolePermissionsUpdateDto
    {
        public IReadOnlyList<RolePermissionAssignmentDto> Permissions { get; set; } = Array.Empty<RolePermissionAssignmentDto>();
    }

    public class UserPermissionDto
    {
        public string Code { get; set; } = string.Empty;
        public string Module { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public AccessScope AccessScope { get; set; }
    }

    public class UpdateUserRoleRequest
    {
        public int RoleId { get; set; }
    }

    public class RbacAccessDiagnosticDto
    {
        public int UserId { get; set; }
        public int? RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public bool IsAdminUser { get; set; }
        public IReadOnlyList<string> PermissionCodes { get; set; } = Array.Empty<string>();
    }
}
