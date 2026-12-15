namespace RealEstateCRM.DTO
{
    public class CompanyProfileTermDto
    {
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
    }

    public class CompanyProfileDto
    {
        public string BrandName { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Tagline { get; set; } = string.Empty;
        public string ReraRegNo { get; set; } = string.Empty;
        public string Gstin { get; set; } = string.Empty;
        public string LogoContentType { get; set; } = string.Empty;
        public string? LogoBase64 { get; set; }
        public string FaviconContentType { get; set; } = string.Empty;
        public string? FaviconBase64 { get; set; }
        public string Address { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Website { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string IfscCode { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;
        public string SignatoryName { get; set; } = string.Empty;
        public string SignatoryMobile { get; set; } = string.Empty;
        public string Jurisdiction { get; set; } = string.Empty;
        public List<CompanyProfileTermDto> Terms { get; set; } = new();
        public DateTime? UpdatedAt { get; set; }
    }

    public class CompanyProfileBrandingDto
    {
        public string BrandName { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Tagline { get; set; } = string.Empty;
        public string ReraRegNo { get; set; } = string.Empty;
        public string LogoContentType { get; set; } = string.Empty;
        public string? LogoBase64 { get; set; }
        public string FaviconContentType { get; set; } = string.Empty;
        public string? FaviconBase64 { get; set; }
    }

    public class CompanyProfileUpsertDto
    {
        public string BrandName { get; set; } = string.Empty;
        public string CompanyName { get; set; } = string.Empty;
        public string Tagline { get; set; } = string.Empty;
        public string ReraRegNo { get; set; } = string.Empty;
        public string Gstin { get; set; } = string.Empty;
        public string LogoContentType { get; set; } = string.Empty;
        public string? LogoBase64 { get; set; }
        public bool RemoveLogo { get; set; }
        public string FaviconContentType { get; set; } = string.Empty;
        public string? FaviconBase64 { get; set; }
        public bool RemoveFavicon { get; set; }
        public string Address { get; set; } = string.Empty;
        public string ContactNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Website { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public string IfscCode { get; set; } = string.Empty;
        public string BranchName { get; set; } = string.Empty;
        public string SignatoryName { get; set; } = string.Empty;
        public string SignatoryMobile { get; set; } = string.Empty;
        public string Jurisdiction { get; set; } = string.Empty;
        public List<CompanyProfileTermDto> Terms { get; set; } = new();
    }

    public class PropertyUpsertDto
    {
        public string Title { get; set; } = string.Empty;
        public string ProjectName { get; set; } = string.Empty;
        public string PropertyType { get; set; } = "Flat";
        public string TransactionType { get; set; } = "Buy";
        public string Locality { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Pincode { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string ReraNumber { get; set; } = string.Empty;
        public decimal? CarpetAreaSqft { get; set; }
        public decimal? BuiltupAreaSqft { get; set; }
        public decimal? PlotAreaSqft { get; set; }
        public string BhkConfig { get; set; } = string.Empty;
        public decimal AskingPrice { get; set; }
        public decimal? PricePerSqft { get; set; }
        public bool IsNegotiable { get; set; } = true;
        public int? OwnerContactId { get; set; }
        public string Status { get; set; } = "Available";
        public int? AssignedAgentId { get; set; }
        public string Description { get; set; } = string.Empty;
        public string Facing { get; set; } = string.Empty;
        public string FloorNumber { get; set; } = string.Empty;
        public string PossessionStatus { get; set; } = string.Empty;
        public int? AgencyId { get; set; }
        public int? Bedrooms { get; set; }
        public int? Bathrooms { get; set; }
        public string? AreaUnit { get; set; }
        public string? ListingAs { get; set; }
        public string? OwnerName { get; set; }
        public decimal? Deposit { get; set; }
        public string? PropertyStatus { get; set; }
        public DateOnly? AvailableFrom { get; set; }
        public string? ShopType { get; set; }
        public string? IdealFor { get; set; }
        public int? SharingOccupancy { get; set; }
        public decimal? PlotLength { get; set; }
        public decimal? PlotBreadth { get; set; }
        public bool? IsUnderLoan { get; set; }
        public short? Furnishing { get; set; }
        public short? PreferredGender { get; set; }
        public short? PreferredTenantType { get; set; }
        public string? GateClosingTime { get; set; }
        public bool? PgRoomCleaning { get; set; }
        public bool? PgLaundry { get; set; }
        public bool? PgWarden { get; set; }
        public bool? PgMess { get; set; }
        public bool? PgParking { get; set; }
        public bool? RuleNoSmoking { get; set; }
        public bool? RuleNoDrinking { get; set; }
        public bool? RuleNoNonVeg { get; set; }
        public string? OtherRules { get; set; }
        public short? FloorsAllowed { get; set; }
        public bool? HasFencing { get; set; }
        public bool? RoadConnected { get; set; }
        public bool? FencingPresent { get; set; }
        public bool? ElectricityAvailable { get; set; }
        public bool? DrainageProvision { get; set; }
        public bool? IsFollowupDone { get; set; }
        public string? Amenities { get; set; }
        public string? NearbyLandmarks { get; set; }
        public string? BrokerFollowupNotes { get; set; }
        public string? Document712 { get; set; }
        public string? PrimaryImageUrl { get; set; }
        public string? State { get; set; }
        public string? District { get; set; }
        public string? DemarcationData { get; set; }
        public string? DemarcationKml { get; set; }
        public List<PropertyMediaUpsertDto>? Media { get; set; }
    }

    public class PropertyMediaUpsertDto
    {
        public string MediaType { get; set; } = "Image";
        public string Title { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
    }

    public class LeadUpsertDto
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string LookingFor { get; set; } = "Buy";
        public string PreferredPropertyType { get; set; } = string.Empty;
        public string PreferredLocations { get; set; } = string.Empty;
        public decimal? BudgetMin { get; set; }
        public decimal? BudgetMax { get; set; }
        public string PreferredBhk { get; set; } = string.Empty;
        public string LeadSource { get; set; } = "Manual";
        public string CampaignName { get; set; } = string.Empty;
        public string Status { get; set; } = "New";
        public string LostReason { get; set; } = string.Empty;
        public int? LeadOwnerId { get; set; }
        public DateTime? NextFollowupAt { get; set; }
        public string Notes { get; set; } = string.Empty;
        public string? PurchaseTimeline { get; set; }
        public string? BuyerPurpose { get; set; }
        public string? FinancingType { get; set; }
        public string? PreferredVisitSlot { get; set; }
        public int? MatchedPropertyId { get; set; }
        public int? AgencyId { get; set; }
        public int? PropertyId { get; set; }
        public string? ClientType { get; set; }
        public string? Priority { get; set; }
        public string? State { get; set; }
        public string? District { get; set; }
        public string? City { get; set; }
        public string? ProgressHistory { get; set; }
        public int? HandledByBrokerId { get; set; }
    }

    public class LeadStatusUpdateDto
    {
        public string Status { get; set; } = string.Empty;
        public string? LostReason { get; set; }
    }

    public class LeadAssignDto
    {
        public int? LeadOwnerId { get; set; }
    }

    public class SiteVisitUpsertDto
    {
        public int LeadId { get; set; }
        public int PropertyId { get; set; }
        public int? AgentId { get; set; }
        public DateTime ScheduledAt { get; set; }
        public bool PickupRequired { get; set; }
        public string VisitStatus { get; set; } = "Scheduled";
        public string BuyerInterest { get; set; } = string.Empty;
        public string Outcome { get; set; } = string.Empty;
        public string FeedbackNotes { get; set; } = string.Empty;
        public DateTime? NextFollowupAt { get; set; }
    }

    public class CompleteSiteVisitDto
    {
        public string VisitStatus { get; set; } = "Completed";
        public string BuyerInterest { get; set; } = "Warm";
        public string Outcome { get; set; } = string.Empty;
        public string FeedbackNotes { get; set; } = string.Empty;
        public DateTime? NextFollowupAt { get; set; }
    }

    public class DealUpsertDto
    {
        public string Title { get; set; } = string.Empty;
        public int? LeadId { get; set; }
        public int? BuyerContactId { get; set; }
        public int? PropertyId { get; set; }
        public int? DealOwnerId { get; set; }
        public decimal AgreedPrice { get; set; }
        public decimal TokenAmount { get; set; }
        public DateTime? TokenPaidAt { get; set; }
        public string TokenPaymentMode { get; set; } = string.Empty;
        public decimal CommissionPercent { get; set; } = 2.0m;
        public decimal? CommissionAmount { get; set; }
        public string CommissionStatus { get; set; } = "Pending";
        public string Status { get; set; } = string.Empty;
        public int? SourceSiteVisitId { get; set; }
        public string LostReason { get; set; } = string.Empty;
        public string? Comment { get; set; }
        public DateTime? ExpectedCloseDate { get; set; }
        public string Notes { get; set; } = string.Empty;
    }

    public class DealStageUpdateDto
    {
        public string Status { get; set; } = string.Empty;
        public string? LostReason { get; set; }
        public string? Comment { get; set; }
        public decimal? TokenAmount { get; set; }
        public DateTime? TokenPaidAt { get; set; }
        public string? TokenPaymentMode { get; set; }
        public string? PaymentReference { get; set; }
    }

    public class MilestoneUpsertDto
    {
        public string MilestoneTitle { get; set; } = string.Empty;
        public DateTime? DueDate { get; set; }
        public decimal AmountDue { get; set; }
        public decimal AmountPaid { get; set; }
        public DateTime? PaidAt { get; set; }
        public string PaymentReference { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public string Notes { get; set; } = string.Empty;
    }

    public class DealDocumentUpsertDto
    {
        public string DocumentType { get; set; } = "KYC ID";
        public string Title { get; set; } = string.Empty;
        public bool IsVerified { get; set; }
        public string FileUrl { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    public class ContactUpsertDto
    {
        public string ContactType { get; set; } = "Buyer";
        public string Salutation { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        public string AlternateMobile { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Locality { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string PanNumber { get; set; } = string.Empty;
        public string ReraBrokerId { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public int? OwnerUserId { get; set; }
    }

    public class FollowUpTaskUpsertDto
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string TaskType { get; set; } = "Callback";
        public string Status { get; set; } = "Pending";
        public string Priority { get; set; } = "Medium";
        public DateTime DueAt { get; set; }
        public int? AssigneeUserId { get; set; }
        public int? RelatedLeadId { get; set; }
        public int? RelatedSiteVisitId { get; set; }
        public int? RelatedDealId { get; set; }
    }

    public class FollowUpPopupEventDto
    {
        public int TaskId { get; set; }
        public int? LeadId { get; set; }
        public string LeadFormattedId { get; set; } = string.Empty;
        public string BuyerName { get; set; } = string.Empty;
        public string Mobile { get; set; } = string.Empty;
        public string TaskTitle { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public int MinutesOverdue { get; set; }
        public bool IsInitialDue { get; set; }
    }

    public class FollowUpAdminEscalationDto
    {
        public int TaskId { get; set; }
        public int? LeadId { get; set; }
        public string LeadFormattedId { get; set; } = string.Empty;
        public string BuyerName { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public int AgentUserId { get; set; }
        public string TaskTitle { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public int MinutesOverdue { get; set; }
        public string Severity { get; set; } = "OVERDUE";
        public DateTime EscalatedAt { get; set; }
    }

    public class WebhookLeadPayloadDto
    {
        public string? ExternalLeadId { get; set; }
        public string? WaMessageId { get; set; }
        public string? FullName { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Mobile { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? LookingFor { get; set; }
        public string? PreferredPropertyType { get; set; }
        public string? PreferredLocations { get; set; }
        public decimal? BudgetMin { get; set; }
        public decimal? BudgetMax { get; set; }
        public string? PreferredBhk { get; set; }
        public string? CampaignName { get; set; }
        public string? Notes { get; set; }
        public string? Platform { get; set; }
        public string? AdId { get; set; }
        public string? AdName { get; set; }
        public string? AdsetId { get; set; }
        public string? AdsetName { get; set; }
        public string? FormId { get; set; }
        public string? FormName { get; set; }
        public int? MatchedPropertyId { get; set; }
        public string? RawFormAnswersJson { get; set; }
        public string? PurchaseTimeline { get; set; }
        public string? BuyerPurpose { get; set; }
        public string? FinancingType { get; set; }
        public string? PreferredVisitSlot { get; set; }
        public string? WaId { get; set; }
        public string? WaProfileName { get; set; }
        public string? ReferralSourceUrl { get; set; }
        public string? ReferralHeadline { get; set; }
        public string? MessageType { get; set; }
        public string? MediaUrl { get; set; }
    }

    public class WhatsAppSendMessageDto
    {
        public string Body { get; set; } = string.Empty;
        public string MessageType { get; set; } = "text";
        public string? MediaUrl { get; set; }
    }
}
