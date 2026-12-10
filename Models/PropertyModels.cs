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
