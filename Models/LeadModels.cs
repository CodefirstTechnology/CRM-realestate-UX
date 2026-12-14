using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RealEstateCRM.Models
{
    [Table("leads")]
    public class Lead : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("first_name")]
        [MaxLength(128)]
        public string FirstName { get; set; } = string.Empty;

        [Column("last_name")]
        [MaxLength(128)]
        public string LastName { get; set; } = string.Empty;

        [Column("mobile")]
        [MaxLength(32)]
        public string Mobile { get; set; } = string.Empty;

        [Column("email")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        /// <summary>Buy | Rent</summary>
        [Column("looking_for")]
        [MaxLength(16)]
        public string LookingFor { get; set; } = "Buy";

        /// <summary>Plot | Flat | Villa | Commercial</summary>
        [Column("preferred_property_type")]
        [MaxLength(40)]
        public string PreferredPropertyType { get; set; } = string.Empty;

        [Column("preferred_locations")]
        [MaxLength(512)]
        public string PreferredLocations { get; set; } = string.Empty;

        [Column("budget_min")]
        public decimal? BudgetMin { get; set; }

        [Column("budget_max")]
        public decimal? BudgetMax { get; set; }

        [Column("preferred_bhk")]
        [MaxLength(32)]
        public string PreferredBhk { get; set; } = string.Empty;

        /// <summary>Meta | WhatsApp | Walk-in | Portal | Referral | Manual</summary>
        [Column("lead_source")]
        [MaxLength(40)]
        public string LeadSource { get; set; } = "Manual";

        [Column("campaign_name")]
        [MaxLength(200)]
        public string CampaignName { get; set; } = string.Empty;

        /// <summary>New | Contacted | Qualified | Visit Scheduled | Visit Done | Negotiating | Converted | Lost</summary>
        [Column("status")]
        [MaxLength(40)]
        public string Status { get; set; } = "New";

        [Column("lost_reason")]
        [MaxLength(512)]
        public string LostReason { get; set; } = string.Empty;

        [Column("lead_owner_id")]
        public int? LeadOwnerId { get; set; }

        [ForeignKey(nameof(LeadOwnerId))]
        public User? LeadOwner { get; set; }

        [Column("next_followup_at")]
        public DateTime? NextFollowupAt { get; set; }

        [Column("notes")]
        public string Notes { get; set; } = string.Empty;

        // --- Ad & Attribution Metadata ---
        [Column("external_lead_id")]
        [MaxLength(128)]
        public string ExternalLeadId { get; set; } = string.Empty;

        /// <summary>fb | ig | whatsapp</summary>
        [Column("platform")]
        [MaxLength(32)]
        public string Platform { get; set; } = string.Empty;

        [Column("ad_id")]
        [MaxLength(128)]
        public string AdId { get; set; } = string.Empty;

        [Column("ad_name")]
        [MaxLength(256)]
        public string AdName { get; set; } = string.Empty;

        [Column("adset_id")]
        [MaxLength(128)]
        public string AdsetId { get; set; } = string.Empty;

        [Column("adset_name")]
        [MaxLength(256)]
        public string AdsetName { get; set; } = string.Empty;

        [Column("form_id")]
        [MaxLength(128)]
        public string FormId { get; set; } = string.Empty;

        [Column("form_name")]
        [MaxLength(256)]
        public string FormName { get; set; } = string.Empty;

        [Column("matched_property_id")]
        public int? MatchedPropertyId { get; set; }

        [ForeignKey(nameof(MatchedPropertyId))]
        public Property? MatchedProperty { get; set; }

        [Column("raw_form_answers_json", TypeName = "jsonb")]
        public string RawFormAnswersJson { get; set; } = "{}";

        // --- Real Estate Buyer Qualification ---
        /// <summary>Immediate (0-30 days) | 1-3 Months | 3-6 Months | Just Exploring</summary>
        [Column("purchase_timeline")]
        [MaxLength(64)]
        public string PurchaseTimeline { get; set; } = string.Empty;

        /// <summary>Self-Use | Investment | Rental Yield</summary>
        [Column("buyer_purpose")]
        [MaxLength(40)]
        public string BuyerPurpose { get; set; } = string.Empty;

        /// <summary>Home Loan Required | Self-Funded | Pre-Approved</summary>
        [Column("financing_type")]
        [MaxLength(40)]
        public string FinancingType { get; set; } = string.Empty;

        /// <summary>Weekday | Saturday | Sunday</summary>
        [Column("preferred_visit_slot")]
        [MaxLength(40)]
        public string PreferredVisitSlot { get; set; } = string.Empty;

        // --- WhatsApp Conversation & CTWA Context ---
        [Column("wa_id")]
        [MaxLength(32)]
        public string WaId { get; set; } = string.Empty;

        [Column("wa_profile_name")]
        [MaxLength(160)]
        public string WaProfileName { get; set; } = string.Empty;

        [Column("referral_source_url")]
        public string ReferralSourceUrl { get; set; } = string.Empty;

        [Column("referral_headline")]
        [MaxLength(512)]
        public string ReferralHeadline { get; set; } = string.Empty;

        [Column("free_reply_window_expires_at")]
        public DateTime? FreeReplyWindowExpiresAt { get; set; }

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

        [Column("agency_id")]
        public int? AgencyId { get; set; } = 1;

        [Column("property_id")]
        public int? PropertyId { get; set; }

        [Column("client_type")]
        [MaxLength(100)]
        public string? ClientType { get; set; } = "Investor";

        [Column("priority")]
        [MaxLength(50)]
        public string? Priority { get; set; } = "Medium";

        [Column("state")]
        [MaxLength(100)]
        public string? State { get; set; }

        [Column("district")]
        [MaxLength(100)]
        public string? District { get; set; }

        [Column("city")]
        [MaxLength(100)]
        public string? City { get; set; }

        [Column("handled_by_broker_id")]
        public int? HandledByBrokerId { get; set; }

        [Column("progress_history", TypeName = "jsonb")]
        public string? ProgressHistory { get; set; } = "[]";
    }

    [Table("whatsapp_messages")]
    public class WhatsAppMessage
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("lead_id")]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public Lead Lead { get; set; } = null!;

        [Column("wa_message_id")]
        [MaxLength(160)]
        public string? WaMessageId { get; set; }

        /// <summary>Inbound | Outbound</summary>
        [Column("direction")]
        [MaxLength(16)]
        public string Direction { get; set; } = "Inbound";

        /// <summary>text | image | document | location | template</summary>
        [Column("message_type")]
        [MaxLength(24)]
        public string MessageType { get; set; } = "text";

        [Column("body")]
        public string Body { get; set; } = string.Empty;

        [Column("media_url")]
        public string MediaUrl { get; set; } = string.Empty;

        /// <summary>Received | Sent | Delivered | Read | Failed</summary>
        [Column("delivery_status")]
        [MaxLength(24)]
        public string DeliveryStatus { get; set; } = "Received";

        [Column("sent_by_user_id")]
        public int? SentByUserId { get; set; }

        [ForeignKey(nameof(SentByUserId))]
        public User? SentByUser { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    [Table("lead_histories")]
    public class LeadHistory : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("lead_id")]
        public int LeadId { get; set; }

        [Column("archived_at")]
        public DateTime ArchivedAt { get; set; }

        [Column("first_name")]
        [MaxLength(128)]
        public string FirstName { get; set; } = string.Empty;

        [Column("last_name")]
        [MaxLength(128)]
        public string LastName { get; set; } = string.Empty;

        [Column("mobile")]
        [MaxLength(32)]
        public string Mobile { get; set; } = string.Empty;

        [Column("email")]
        [MaxLength(256)]
        public string Email { get; set; } = string.Empty;

        [Column("status")]
        [MaxLength(40)]
        public string Status { get; set; } = string.Empty;

        [Column("lead_owner_id")]
        public int? LeadOwnerId { get; set; }

        [Column("lost_reason")]
        [MaxLength(512)]
        public string LostReason { get; set; } = string.Empty;

        [Column("created_by")]
        public int? CreatedBy { get; set; }

        [Column("updated_by")]
        public int? UpdatedBy { get; set; }
    }

    [Table("lead_activities")]
    public class LeadActivity
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("lead_id")]
        public int LeadId { get; set; }

        [Column("activity_type")]
        [MaxLength(48)]
        public string ActivityType { get; set; } = string.Empty;

        [Column("message")]
        public string Message { get; set; } = string.Empty;

        [Column("actor_user_id")]
        public int? ActorUserId { get; set; }

        [Column("actor_name")]
        [MaxLength(160)]
        public string ActorName { get; set; } = string.Empty;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    [Table("activity_logs")]
    public class ActivityLog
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

        [Column("action_type")]
        [MaxLength(48)]
        public string ActionType { get; set; } = string.Empty;

        [Column("actor_user_id")]
        public int? ActorUserId { get; set; }

        [Column("actor_name")]
        [MaxLength(160)]
        public string ActorName { get; set; } = string.Empty;

        [Column("field_name")]
        [MaxLength(64)]
        public string? FieldName { get; set; }

        [Column("old_value")]
        public string? OldValue { get; set; }

        [Column("new_value")]
        public string? NewValue { get; set; }

        [Column("related_record_type")]
        [MaxLength(48)]
        public string? RelatedRecordType { get; set; }

        [Column("related_record_id")]
        public int? RelatedRecordId { get; set; }

        [Column("message")]
        public string Message { get; set; } = string.Empty;

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }

    [Table("lead_sync_sources")]
    public class LeadSyncSource
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("code")]
        [MaxLength(32)]
        public string Code { get; set; } = string.Empty;

        [Column("name")]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Column("marker_name")]
        [MaxLength(64)]
        public string MarkerName { get; set; } = string.Empty;

        [Column("is_active")]
        public bool IsActive { get; set; } = true;

        public LeadSyncSourceConfig? Config { get; set; }
        public LeadSyncRoundRobinState? RoundRobinState { get; set; }
        public List<LeadSyncSourceAssignment> Assignments { get; set; } = new();
    }

    [Table("lead_sync_source_configs")]
    public class LeadSyncSourceConfig
    {
        [Key]
        [Column("source_id")]
        public int SourceId { get; set; }

        [ForeignKey(nameof(SourceId))]
        public LeadSyncSource Source { get; set; } = null!;

        [Column("is_enabled")]
        public bool IsEnabled { get; set; } = true;

        [Column("webhook_url")]
        [MaxLength(512)]
        public string WebhookUrl { get; set; } = string.Empty;

        [Column("verify_token")]
        [MaxLength(128)]
        public string VerifyToken { get; set; } = string.Empty;

        [Column("secret_or_api_key")]
        [MaxLength(256)]
        public string SecretOrApiKey { get; set; } = string.Empty;

        [Column("phone_number_id")]
        [MaxLength(64)]
        public string PhoneNumberId { get; set; } = string.Empty;

        [Column("default_campaign_name")]
        [MaxLength(160)]
        public string DefaultCampaignName { get; set; } = string.Empty;

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }

    [Table("lead_sync_source_assignments")]
    public class LeadSyncSourceAssignment
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("source_id")]
        public int SourceId { get; set; }

        [ForeignKey(nameof(SourceId))]
        public LeadSyncSource Source { get; set; } = null!;

        [Column("user_id")]
        public int UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public User User { get; set; } = null!;

        [Column("sort_order")]
        public int SortOrder { get; set; }
    }

    [Table("lead_sync_round_robin_states")]
    public class LeadSyncRoundRobinState
    {
        [Key]
        [Column("source_id")]
        public int SourceId { get; set; }

        [ForeignKey(nameof(SourceId))]
        public LeadSyncSource Source { get; set; } = null!;

        [Column("next_index")]
        public int NextIndex { get; set; }

        [Column("updated_at")]
        public DateTime UpdatedAt { get; set; }
    }

    [Table("lead_sync_logs")]
    public class LeadSyncLog
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("source_id")]
        public int SourceId { get; set; }

        [ForeignKey(nameof(SourceId))]
        public LeadSyncSource Source { get; set; } = null!;

        [Column("received_at")]
        public DateTime ReceivedAt { get; set; }

        [Column("status")]
        [MaxLength(32)]
        public string Status { get; set; } = "Success";

        [Column("lead_id")]
        public int? LeadId { get; set; }

        [Column("assigned_user_id")]
        public int? AssignedUserId { get; set; }

        [Column("payload_summary")]
        public string PayloadSummary { get; set; } = string.Empty;
    }
}
