using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RealEstateCRM.Models
{
    [Table("contacts")]
    public class Contact : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        /// <summary>Buyer | Property Owner | Investor | Channel Partner</summary>
        [Column("contact_type")]
        [MaxLength(40)]
        public string ContactType { get; set; } = "Buyer";

        [Column("salutation")]
        [MaxLength(20)]
        public string Salutation { get; set; } = string.Empty;

        [Column("first_name")]
        [MaxLength(128)]
        public string FirstName { get; set; } = string.Empty;

        [Column("last_name")]
        [MaxLength(128)]
        public string LastName { get; set; } = string.Empty;

        [Column("mobile")]
        [MaxLength(32)]
        public string Mobile { get; set; } = string.Empty;

        [Column("alternate_mobile")]
        [MaxLength(32)]
        public string AlternateMobile { get; set; } = string.Empty;

        [Column("email")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Column("city")]
        [MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [Column("locality")]
        [MaxLength(150)]
        public string Locality { get; set; } = string.Empty;

        [Column("address")]
        public string Address { get; set; } = string.Empty;

        [Column("pan_number")]
        [MaxLength(20)]
        public string PanNumber { get; set; } = string.Empty;

        [Column("rera_broker_id")]
        [MaxLength(64)]
        public string ReraBrokerId { get; set; } = string.Empty;

        [Column("notes")]
        public string Notes { get; set; } = string.Empty;

        [Column("owner_user_id")]
        public int? OwnerUserId { get; set; }

        [ForeignKey(nameof(OwnerUserId))]
        public User? OwnerUser { get; set; }

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }
    }
}
