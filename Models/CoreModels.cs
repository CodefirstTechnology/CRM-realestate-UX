using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace RealEstateCRM.Models
{
    public interface IAuditableByUser
    {
        int? CreatedBy { get; set; }
        int? UpdatedBy { get; set; }
    }

    public interface IMasterDataEntity
    {
        int Id { get; set; }
        string Name { get; set; }
        bool IsActive { get; set; }
        DateTime CreatedAt { get; set; }
        DateTime UpdatedAt { get; set; }
        DateTime LastModified { get; set; }
    }

    public enum AccessScope
    {
        Own = 0,
        Team = 1,
        All = 2,
    }

    [Table("crm_roles")]
    public class Role : IMasterDataEntity, IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("name")]
        [MaxLength(128)]
        public string Name { get; set; } = string.Empty;

        [Column("description")]
        public string Description { get; set; } = string.Empty;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }

        [Column("last_modified")]
        public DateTime LastModified { get; set; }

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }
    }

    [Table("crm_permissions")]
    public class Permission
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("module")]
        [MaxLength(64)]
        public string Module { get; set; } = string.Empty;

        [Column("action")]
        [MaxLength(64)]
        public string Action { get; set; } = string.Empty;

        [Column("description")]
        public string Description { get; set; } = string.Empty;

        [Column("code")]
        [MaxLength(128)]
        public string Code { get; set; } = string.Empty;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    [Table("crm_role_permissions")]
    public class RolePermission
    {
        [Column("role_id")]
        public int RoleId { get; set; }

        [ForeignKey(nameof(RoleId))]
        public Role Role { get; set; } = null!;

        [Column("permission_id")]
        public int PermissionId { get; set; }

        [ForeignKey(nameof(PermissionId))]
        public Permission Permission { get; set; } = null!;

        [Column("access_scope")]
        public AccessScope AccessScope { get; set; } = AccessScope.Own;
    }

    [Table("users")]
    public class User : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("full_name")]
        [MaxLength(256)]
        public string FullName { get; set; } = string.Empty;

        [Column("email")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Column("phone")]
        [MaxLength(64)]
        public string Phone { get; set; } = string.Empty;

        [Column("password_hash")]
        [MaxLength(256)]
        [JsonIgnore]
        public string PasswordHash { get; set; } = string.Empty;

        [Column("role_id")]
        public int? RoleId { get; set; }

        [ForeignKey(nameof(RoleId))]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public Role? Role { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("is_online")]
        public bool IsOnline { get; set; } = false;

        [Column("last_active_at")]
        public DateTime? LastActiveAt { get; set; }

        [Column("first_login_at")]
        public DateTime? FirstLoginAt { get; set; }

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }

        [Column("agency_id")]
        public int? AgencyId { get; set; } = 1;

        [Column("agency_name")]
        [MaxLength(255)]
        public string? AgencyName { get; set; } = "Vanik Ventures";

        [Column("referral_code")]
        [MaxLength(16)]
        public string? ReferralCode { get; set; }

        [Column("profile_pic")]
        public string? ProfilePic { get; set; }

        [Column("emergency_contact")]
        [MaxLength(50)]
        public string? EmergencyContact { get; set; } = string.Empty;

        [Column("address")]
        public string? Address { get; set; } = string.Empty;

        [Column("is_deleted")]
        public bool? IsDeleted { get; set; } = false;
    }

    [Table("company_profiles")]
    public class CompanyProfile
    {
        [Key]
        [Column("id")]
        public int Id { get; set; } = 1;

        [Column("brand_name")]
        [MaxLength(128)]
        public string BrandName { get; set; } = string.Empty;

        [Column("company_name")]
        [MaxLength(512)]
        public string CompanyName { get; set; } = string.Empty;

        [Column("tagline")]
        [MaxLength(512)]
        public string Tagline { get; set; } = string.Empty;

        [Column("rera_reg_no")]
        [MaxLength(128)]
        public string ReraRegNo { get; set; } = string.Empty;

        [Column("gstin")]
        [MaxLength(32)]
        public string Gstin { get; set; } = string.Empty;

        [Column("logo_content_type")]
        [MaxLength(64)]
        public string LogoContentType { get; set; } = string.Empty;

        [Column("logo_base64")]
        public string LogoBase64 { get; set; } = string.Empty;

        [Column("favicon_content_type")]
        [MaxLength(64)]
        public string FaviconContentType { get; set; } = string.Empty;

        [Column("favicon_base64")]
        public string FaviconBase64 { get; set; } = string.Empty;

        [Column("address")]
        public string Address { get; set; } = string.Empty;

        [Column("contact_number")]
        [MaxLength(64)]
        public string ContactNumber { get; set; } = string.Empty;

        [Column("email")]
        [MaxLength(512)]
        public string Email { get; set; } = string.Empty;

        [Column("website")]
        [MaxLength(256)]
        public string Website { get; set; } = string.Empty;

        [Column("bank_name")]
        [MaxLength(256)]
        public string BankName { get; set; } = string.Empty;

        [Column("account_number")]
        [MaxLength(64)]
        public string AccountNumber { get; set; } = string.Empty;

        [Column("ifsc_code")]
        [MaxLength(32)]
        public string IfscCode { get; set; } = string.Empty;

        [Column("branch_name")]
        [MaxLength(256)]
        public string BranchName { get; set; } = string.Empty;

        [Column("signatory_name")]
        [MaxLength(256)]
        public string SignatoryName { get; set; } = string.Empty;

        [Column("signatory_mobile")]
        [MaxLength(64)]
        public string SignatoryMobile { get; set; } = string.Empty;

        [Column("jurisdiction")]
        [MaxLength(256)]
        public string Jurisdiction { get; set; } = string.Empty;

        [Column("terms_conditions_json")]
        public string TermsConditionsJson { get; set; } = string.Empty;

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }
}
