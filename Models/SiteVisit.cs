using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RealEstateCRM.Models
{
    [Table("site_visits")]
    public class SiteVisit : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("visit_code")]
        [MaxLength(32)]
        public string VisitCode { get; set; } = string.Empty;

        [Column("lead_id")]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public Lead Lead { get; set; } = null!;

        [Column("property_id")]
        public int PropertyId { get; set; }

        [ForeignKey(nameof(PropertyId))]
        public Property Property { get; set; } = null!;

        [Column("agent_id")]
        public int? AgentId { get; set; }

        [ForeignKey(nameof(AgentId))]
        public User? Agent { get; set; }

        [Column("scheduled_at")]
        public DateTime ScheduledAt { get; set; }

        [Column("completed_at")]
        public DateTime? CompletedAt { get; set; }

        [Column("pickup_required")]
        public bool PickupRequired { get; set; }

        /// <summary>Scheduled | Rescheduled | Completed | NoShow | Cancelled</summary>
        [Column("visit_status")]
        [MaxLength(32)]
        public string VisitStatus { get; set; } = "Scheduled";

        /// <summary>Hot | Warm | Cold</summary>
        [Column("buyer_interest")]
        [MaxLength(24)]
        public string BuyerInterest { get; set; } = string.Empty;

        /// <summary>Positive | Neutral | Negative</summary>
        [Column("outcome")]
        [MaxLength(32)]
        public string Outcome { get; set; } = string.Empty;

        [Column("feedback_notes")]
        public string FeedbackNotes { get; set; } = string.Empty;

        [Column("next_followup_at")]
        public DateTime? NextFollowupAt { get; set; }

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
