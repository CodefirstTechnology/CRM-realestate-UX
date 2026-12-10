using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RealEstateCRM.Models
{
    [Table("follow_ups")]
    public class FollowUpTask : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("title")]
        [MaxLength(256)]
        public string Title { get; set; } = string.Empty;

        [Column("description")]
        public string Description { get; set; } = string.Empty;

        /// <summary>Callback | Site Visit Follow-up | Document Collection | Payment Reminder | General</summary>
        [Column("task_type")]
        [MaxLength(48)]
        public string TaskType { get; set; } = "Callback";

        /// <summary>Pending | In Progress | Completed | Cancelled</summary>
        [Column("status")]
        [MaxLength(32)]
        public string Status { get; set; } = "Pending";

        /// <summary>Low | Medium | High | Urgent</summary>
        [Column("priority")]
        [MaxLength(24)]
        public string Priority { get; set; } = "Medium";

        [Column("due_at")]
        public DateTime DueAt { get; set; }

        [Column("completed_at")]
        public DateTime? CompletedAt { get; set; }

        [Column("assignee_user_id")]
        public int? AssigneeUserId { get; set; }

        [ForeignKey(nameof(AssigneeUserId))]
        public User? AssigneeUser { get; set; }

        [Column("related_lead_id")]
        public int? RelatedLeadId { get; set; }

        [ForeignKey(nameof(RelatedLeadId))]
        public Lead? RelatedLead { get; set; }

        [Column("related_site_visit_id")]
        public int? RelatedSiteVisitId { get; set; }

        [ForeignKey(nameof(RelatedSiteVisitId))]
        public SiteVisit? RelatedSiteVisit { get; set; }

        [Column("related_deal_id")]
        public int? RelatedDealId { get; set; }

        [ForeignKey(nameof(RelatedDealId))]
        public Deal? RelatedDeal { get; set; }

        [Column("first_due_alert_sent_at")]
        public DateTime? FirstDueAlertSentAt { get; set; }

        [Column("last_repetition_alert_sent_at")]
        public DateTime? LastRepetitionAlertSentAt { get; set; }

        [Column("is_escalated_to_admin")]
        public bool IsEscalatedToAdmin { get; set; }

        [Column("escalated_to_admin_at")]
        public DateTime? EscalatedToAdminAt { get; set; }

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

    [Table("notes")]
    public class Note : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("entity_type")]
        [MaxLength(48)]
        public string EntityType { get; set; } = string.Empty;

        [Column("entity_id")]
        public int EntityId { get; set; }

        [Column("title")]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Column("body")]
        public string Body { get; set; } = string.Empty;

        [Column("author_id")]
        public int? AuthorId { get; set; }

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

    [Table("comments")]
    public class Comment : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("entity_type")]
        [MaxLength(48)]
        public string EntityType { get; set; } = string.Empty;

        [Column("entity_id")]
        public int EntityId { get; set; }

        [Column("body")]
        public string Body { get; set; } = string.Empty;

        [Column("author_id")]
        public int? AuthorId { get; set; }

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
