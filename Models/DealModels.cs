using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace RealEstateCRM.Models
{
    [Table("deals")]
    public class Deal : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("deal_number")]
        [MaxLength(32)]
        public string DealNumber { get; set; } = string.Empty;

        [Column("title")]
        [MaxLength(256)]
        public string Title { get; set; } = string.Empty;

        [Column("lead_id")]
        public int? LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public Lead? Lead { get; set; }

        [Column("buyer_contact_id")]
        public int? BuyerContactId { get; set; }

        [ForeignKey(nameof(BuyerContactId))]
        public Contact? BuyerContact { get; set; }

        [Column("property_id")]
        public int? PropertyId { get; set; }

        [ForeignKey(nameof(PropertyId))]
        public Property? Property { get; set; }

        [Column("deal_owner_id")]
        public int? DealOwnerId { get; set; }

        [ForeignKey(nameof(DealOwnerId))]
        public User? DealOwner { get; set; }

        [Column("agreed_price")]
        public decimal AgreedPrice { get; set; }

        [Column("token_amount")]
        public decimal TokenAmount { get; set; }

        [Column("token_paid_at")]
        public DateTime? TokenPaidAt { get; set; }

        [Column("token_payment_mode")]
        [MaxLength(48)]
        public string TokenPaymentMode { get; set; } = string.Empty;

        [Column("commission_percent")]
        public decimal CommissionPercent { get; set; } = 2.0m;

        [Column("commission_amount")]
        public decimal CommissionAmount { get; set; }

        /// <summary>Pending | Received</summary>
        [Column("commission_status")]
        [MaxLength(24)]
        public string CommissionStatus { get; set; } = "Pending";

        /// <summary>Discussion | Token Paid | Hold | Agreement | Loan Processing | Registration | Closed Won | Lost</summary>
        [Column("status")]
        [MaxLength(40)]
        public string Status { get; set; } = "Discussion";

        [Column("source_site_visit_id")]
        public int? SourceSiteVisitId { get; set; }

        [ForeignKey(nameof(SourceSiteVisitId))]
        public SiteVisit? SourceSiteVisit { get; set; }

        [Column("lost_reason")]
        [MaxLength(512)]
        public string LostReason { get; set; } = string.Empty;

        [Column("expected_close_date")]
        public DateTime? ExpectedCloseDate { get; set; }

        [Column("notes")]
        public string Notes { get; set; } = string.Empty;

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

        public List<DealPaymentMilestone> PaymentMilestones { get; set; } = new();
        public List<DealDocument> Documents { get; set; } = new();
    }

    [Table("deal_stage_histories")]
    public class DealStageHistory
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("deal_id")]
        public int DealId { get; set; }

        [JsonIgnore]
        [ForeignKey(nameof(DealId))]
        public Deal Deal { get; set; } = null!;

        [Column("previous_stage")]
        [MaxLength(48)]
        public string PreviousStage { get; set; } = string.Empty;

        [Column("new_stage")]
        [MaxLength(48)]
        public string NewStage { get; set; } = string.Empty;

        [Column("changed_by_user_id")]
        public int? ChangedByUserId { get; set; }

        [Column("changed_at")]
        public DateTime ChangedAt { get; set; }

        [Column("comment")]
        public string Comment { get; set; } = string.Empty;
    }

    [Table("deal_payment_milestones")]
    public class DealPaymentMilestone : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("deal_id")]
        public int DealId { get; set; }

        [JsonIgnore]
        [ForeignKey(nameof(DealId))]
        public Deal Deal { get; set; } = null!;

        [Column("milestone_title")]
        [MaxLength(160)]
        public string MilestoneTitle { get; set; } = string.Empty;

        [Column("due_date")]
        public DateTime? DueDate { get; set; }

        [Column("amount_due")]
        public decimal AmountDue { get; set; }

        [Column("amount_paid")]
        public decimal AmountPaid { get; set; }

        [Column("paid_at")]
        public DateTime? PaidAt { get; set; }

        [Column("payment_reference")]
        [MaxLength(128)]
        public string PaymentReference { get; set; } = string.Empty;

        /// <summary>Pending | Paid | Overdue</summary>
        [Column("status")]
        [MaxLength(24)]
        public string Status { get; set; } = "Pending";

        [Column("notes")]
        public string Notes { get; set; } = string.Empty;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }
    }

    [Table("deal_documents")]
    public class DealDocument : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("deal_id")]
        public int DealId { get; set; }

        [JsonIgnore]
        [ForeignKey(nameof(DealId))]
        public Deal Deal { get; set; } = null!;

        /// <summary>KYC ID | Token Receipt | Allotment Letter | Sale Agreement | RERA Doc | Index II</summary>
        [Column("document_type")]
        [MaxLength(48)]
        public string DocumentType { get; set; } = "KYC ID";

        [Column("title")]
        [MaxLength(160)]
        public string Title { get; set; } = string.Empty;

        [Column("is_verified")]
        public bool IsVerified { get; set; }

        [Column("verified_by")]
        public int? VerifiedBy { get; set; }

        [Column("verified_at")]
        public DateTime? VerifiedAt { get; set; }

        [Column("file_url")]
        public string FileUrl { get; set; } = string.Empty;

        [Column("notes")]
        public string Notes { get; set; } = string.Empty;

        [Column("uploaded_at")]
        public DateTime UploadedAt { get; set; }

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }
    }
}
