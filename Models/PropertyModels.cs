using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace RealEstateCRM.Models
{
    [Table("properties")]
    public class Property : IAuditableByUser
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("property_code")]
        [MaxLength(32)]
        public string PropertyCode { get; set; } = string.Empty;

        [Column("title")]
        [MaxLength(256)]
        public string Title { get; set; } = string.Empty;

        [Column("project_name")]
        [MaxLength(200)]
        public string ProjectName { get; set; } = string.Empty;

        /// <summary>Plot | Flat | Villa | Commercial</summary>
        [Column("property_type")]
        [MaxLength(32)]
        public string PropertyType { get; set; } = "Flat";

        /// <summary>Buy | Rent</summary>
        [Column("transaction_type")]
        [MaxLength(16)]
        public string TransactionType { get; set; } = "Buy";

        [Column("locality")]
        [MaxLength(150)]
        public string Locality { get; set; } = string.Empty;

        [Column("city")]
        [MaxLength(100)]
        public string City { get; set; } = string.Empty;

        [Column("pincode")]
        [MaxLength(16)]
        public string Pincode { get; set; } = string.Empty;

        [Column("address")]
        public string Address { get; set; } = string.Empty;

        [Column("rera_number")]
        [MaxLength(64)]
        public string ReraNumber { get; set; } = string.Empty;

        [Column("carpet_area_sqft")]
        public decimal? CarpetAreaSqft { get; set; }

        [Column("builtup_area_sqft")]
        public decimal? BuiltupAreaSqft { get; set; }

        [Column("plot_area_sqft")]
        public decimal? PlotAreaSqft { get; set; }

        [Column("bhk_config")]
        [MaxLength(32)]
        public string BhkConfig { get; set; } = string.Empty;

        [Column("asking_price")]
        public decimal AskingPrice { get; set; }

        [Column("price_per_sqft")]
        public decimal? PricePerSqft { get; set; }

        [Column("is_negotiable")]
        public bool IsNegotiable { get; set; } = true;

        [Column("owner_contact_id")]
        public int? OwnerContactId { get; set; }

        [ForeignKey(nameof(OwnerContactId))]
        public Contact? OwnerContact { get; set; }

        /// <summary>Available | Hold | Sold | Rented</summary>
        [Column("status")]
        [MaxLength(24)]
        public string Status { get; set; } = "Available";

        [Column("assigned_agent_id")]
        public int? AssignedAgentId { get; set; }

        [ForeignKey(nameof(AssignedAgentId))]
        public User? AssignedAgent { get; set; }

        [Column("description")]
        public string Description { get; set; } = string.Empty;

        [Column("facing")]
        [MaxLength(32)]
        public string Facing { get; set; } = string.Empty;

        [Column("floor_number")]
        [MaxLength(32)]
        public string FloorNumber { get; set; } = string.Empty;

        [Column("possession_status")]
        [MaxLength(64)]
        public string PossessionStatus { get; set; } = string.Empty;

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

        [Column("bedrooms")]
        public int? Bedrooms { get; set; } = 0;

        [Column("bathrooms")]
        public int? Bathrooms { get; set; } = 0;

        [Column("area_unit")]
        [MaxLength(50)]
        public string? AreaUnit { get; set; } = "Sq.ft";

        [Column("listing_as")]
        [MaxLength(100)]
        public string? ListingAs { get; set; } = "Direct";

        [Column("owner_name")]
        [MaxLength(255)]
        public string? OwnerName { get; set; }

        [Column("deposit")]
        public decimal? Deposit { get; set; }

        [Column("property_status")]
        [MaxLength(50)]
        public string? PropertyStatus { get; set; }

        [Column("available_from")]
        public DateOnly? AvailableFrom { get; set; }

        [Column("shop_type")]
        [MaxLength(100)]
        public string? ShopType { get; set; }

        [Column("ideal_for")]
        [MaxLength(255)]
        public string? IdealFor { get; set; }

        [Column("sharing_occupancy")]
        public int? SharingOccupancy { get; set; }

        [Column("plot_length")]
        public decimal? PlotLength { get; set; }

        [Column("plot_breadth")]
        public decimal? PlotBreadth { get; set; }

        [Column("is_under_loan")]
        public bool? IsUnderLoan { get; set; } = false;

        [Column("furnishing")]
        public short? Furnishing { get; set; }

        [Column("preferred_gender")]
        public short? PreferredGender { get; set; }

        [Column("preferred_tenant_type")]
        public short? PreferredTenantType { get; set; }

        [Column("gate_closing_time")]
        [MaxLength(50)]
        public string? GateClosingTime { get; set; }

        [Column("pg_room_cleaning")]
        public bool? PgRoomCleaning { get; set; } = false;

        [Column("pg_laundry")]
        public bool? PgLaundry { get; set; } = false;

        [Column("pg_warden")]
        public bool? PgWarden { get; set; } = false;

        [Column("pg_mess")]
        public bool? PgMess { get; set; } = false;

        [Column("pg_parking")]
        public bool? PgParking { get; set; } = false;

        [Column("rule_no_smoking")]
        public bool? RuleNoSmoking { get; set; } = false;

        [Column("rule_no_drinking")]
        public bool? RuleNoDrinking { get; set; } = false;

        [Column("rule_no_non_veg")]
        public bool? RuleNoNonVeg { get; set; } = false;

        [Column("other_rules")]
        public string? OtherRules { get; set; } = string.Empty;

        [Column("floors_allowed")]
        public short? FloorsAllowed { get; set; }

        [Column("has_fencing")]
        public bool? HasFencing { get; set; } = false;

        [Column("road_connected")]
        public bool? RoadConnected { get; set; } = false;

        [Column("fencing_present")]
        public bool? FencingPresent { get; set; } = false;

        [Column("electricity_available")]
        public bool? ElectricityAvailable { get; set; } = false;

        [Column("drainage_provision")]
        public bool? DrainageProvision { get; set; } = false;

        [Column("is_followup_done")]
        public bool? IsFollowupDone { get; set; } = false;

        [Column("amenities")]
        public string? Amenities { get; set; } = "[]";

        [Column("nearby_landmarks")]
        public string? NearbyLandmarks { get; set; } = string.Empty;

        [Column("broker_followup_notes")]
        public string? BrokerFollowupNotes { get; set; } = string.Empty;

        [Column("document_712")]
        public string? Document712 { get; set; }

        [Column("primary_image_url")]
        public string? PrimaryImageUrl { get; set; }

        [Column("state")]
        [MaxLength(100)]
        public string? State { get; set; }

        [Column("district")]
        [MaxLength(100)]
        public string? District { get; set; }

        [Column("demarcation_data", TypeName = "jsonb")]
        public string? DemarcationData { get; set; }

        [Column("demarcation_kml")]
        public string? DemarcationKml { get; set; }

        public List<PropertyMedia> Media { get; set; } = new();
    }

    [Table("property_media")]
    public class PropertyMedia
    {
        [Key]
        [Column("id")]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Column("property_id")]
        public int PropertyId { get; set; }

        [JsonIgnore]
        [ForeignKey(nameof(PropertyId))]
        public Property Property { get; set; } = null!;

        /// <summary>Image | Brochure | FloorPlan | Video</summary>
        [Column("media_type")]
        [MaxLength(32)]
        public string MediaType { get; set; } = "Image";

        [Column("title")]
        [MaxLength(160)]
        public string Title { get; set; } = string.Empty;

        [Column("url")]
        public string Url { get; set; } = string.Empty;

        [Column("is_primary")]
        public bool IsPrimary { get; set; }

        [Column("created_at")]
        public DateTime CreatedAt { get; set; }
    }
}
