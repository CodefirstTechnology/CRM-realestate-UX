using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/properties")]
    [ApiController]
    public class PropertiesController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public PropertiesController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int userId,
            [FromQuery] string? search = null,
            [FromQuery] string? city = null,
            [FromQuery] string? locality = null,
            [FromQuery] string? propertyType = null,
            [FromQuery] string? transactionType = null,
            [FromQuery] string? status = null,
            [FromQuery] decimal? minBudget = null,
            [FromQuery] decimal? maxBudget = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.view");
            if (err != null) return err;

            var q = _db.Properties.AsNoTracking()
                .Include(p => p.OwnerContact)
                .Include(p => p.AssignedAgent)
                .Include(p => p.Media)
                .Where(p => p.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                q = q.Where(p =>
                    p.Title.ToLower().Contains(term) ||
                    p.PropertyCode.ToLower().Contains(term) ||
                    p.ProjectName.ToLower().Contains(term) ||
                    p.Locality.ToLower().Contains(term) ||
                    p.City.ToLower().Contains(term));
            }
            if (!string.IsNullOrWhiteSpace(city))
                q = q.Where(p => p.City.ToLower().Contains(city.Trim().ToLower()));
            if (!string.IsNullOrWhiteSpace(locality))
                q = q.Where(p => p.Locality.ToLower().Contains(locality.Trim().ToLower()));
            if (!string.IsNullOrWhiteSpace(propertyType))
                q = q.Where(p => p.PropertyType.ToLower() == propertyType.Trim().ToLower());
            if (!string.IsNullOrWhiteSpace(transactionType))
                q = q.Where(p => p.TransactionType.ToLower() == transactionType.Trim().ToLower());
            if (!string.IsNullOrWhiteSpace(status))
                q = q.Where(p => p.Status.ToLower() == status.Trim().ToLower());
            if (minBudget.HasValue)
                q = q.Where(p => p.AskingPrice >= minBudget.Value);
            if (maxBudget.HasValue)
                q = q.Where(p => p.AskingPrice <= maxBudget.Value);

            var rows = await q.OrderByDescending(p => p.Id)
                .Select(p => new
                {
                    p.Id,
                    p.PropertyCode,
                    p.Title,
                    p.ProjectName,
                    p.PropertyType,
                    p.TransactionType,
                    p.Locality,
                    p.City,
                    p.Pincode,
                    p.Address,
                    p.ReraNumber,
                    p.CarpetAreaSqft,
                    p.BuiltupAreaSqft,
                    p.PlotAreaSqft,
                    p.BhkConfig,
                    p.AskingPrice,
                    p.PricePerSqft,
                    p.IsNegotiable,
                    p.OwnerContactId,
                    ownerName = p.OwnerContact != null ? (p.OwnerContact.FirstName + " " + p.OwnerContact.LastName).Trim() : p.OwnerName,
                    ownerMobile = p.OwnerContact != null ? p.OwnerContact.Mobile : null,
                    p.Status,
                    p.AssignedAgentId,
                    assignedAgentName = p.AssignedAgent != null ? p.AssignedAgent.FullName : null,
                    p.Facing,
                    p.FloorNumber,
                    p.PossessionStatus,
                    p.Description,
                    p.CreatedAt,
                    p.UpdatedAt,
                    p.AgencyId,
                    p.Bedrooms,
                    p.Bathrooms,
                    p.AreaUnit,
                    p.ListingAs,
                    p.Deposit,
                    p.PropertyStatus,
                    p.AvailableFrom,
                    p.ShopType,
                    p.IdealFor,
                    p.SharingOccupancy,
                    p.PlotLength,
                    p.PlotBreadth,
                    p.IsUnderLoan,
                    p.Furnishing,
                    p.PreferredGender,
                    p.PreferredTenantType,
                    p.GateClosingTime,
                    p.PgRoomCleaning,
                    p.PgLaundry,
                    p.PgWarden,
                    p.PgMess,
                    p.PgParking,
                    p.RuleNoSmoking,
                    p.RuleNoDrinking,
                    p.RuleNoNonVeg,
                    p.OtherRules,
                    p.FloorsAllowed,
                    p.HasFencing,
                    p.RoadConnected,
                    p.FencingPresent,
                    p.ElectricityAvailable,
                    p.DrainageProvision,
                    p.IsFollowupDone,
                    p.Amenities,
                    p.NearbyLandmarks,
                    p.BrokerFollowupNotes,
                    p.Document712,
                    p.State,
                    p.District,
                    p.DemarcationData,
                    p.DemarcationKml,
                    primaryImageUrl = p.PrimaryImageUrl
                                      ?? p.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
                                      ?? p.Media.Select(m => m.Url).FirstOrDefault(),
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.view");
            if (err != null) return err;

            var p = await _db.Properties.AsNoTracking()
                .Include(x => x.OwnerContact)
                .Include(x => x.AssignedAgent)
                .Include(x => x.Media)
                .FirstOrDefaultAsync(x => x.Id == id && x.IsActive);

            if (p == null) return NotFound();

            // Auto-matched buyer leads: matching transaction_type (looking_for), property_type (or empty), locality/budget
            var matchingLeads = await _db.Leads.AsNoTracking()
                .Include(l => l.LeadOwner)
                .Where(l => l.IsActive && l.Status != "Lost" && l.Status != "Converted")
                .Where(l => l.LookingFor.ToLower() == p.TransactionType.ToLower())
                .Where(l => string.IsNullOrEmpty(l.PreferredPropertyType) || l.PreferredPropertyType.ToLower() == p.PropertyType.ToLower())
                .Where(l => (!l.BudgetMin.HasValue || p.AskingPrice >= l.BudgetMin.Value * 0.85m)
                         && (!l.BudgetMax.HasValue || p.AskingPrice <= l.BudgetMax.Value * 1.15m))
                .OrderByDescending(l => l.PreferredLocations.ToLower().Contains(p.Locality.ToLower()))
                .ThenByDescending(l => l.Id)
                .Take(12)
                .Select(l => new
                {
                    l.Id,
                    leadName = (l.FirstName + " " + l.LastName).Trim(),
                    l.Mobile,
                    l.Email,
                    l.PreferredLocations,
                    l.PreferredBhk,
                    l.BudgetMin,
                    l.BudgetMax,
                    l.Status,
                    l.LeadSource,
                    leadOwnerName = l.LeadOwner != null ? l.LeadOwner.FullName : "Unassigned",
                    localityMatch = !string.IsNullOrEmpty(p.Locality) && l.PreferredLocations.ToLower().Contains(p.Locality.ToLower()),
                })
                .ToListAsync();

            var scheduledVisits = await _db.SiteVisits.AsNoTracking()
                .Include(v => v.Lead)
                .Include(v => v.Agent)
                .Where(v => v.IsActive && v.PropertyId == id)
                .OrderByDescending(v => v.ScheduledAt)
                .Select(v => new
                {
                    v.Id,
                    v.VisitCode,
                    v.LeadId,
                    leadName = (v.Lead.FirstName + " " + v.Lead.LastName).Trim(),
                    leadMobile = v.Lead.Mobile,
                    v.ScheduledAt,
                    v.VisitStatus,
                    v.BuyerInterest,
                    v.FeedbackNotes,
                    agentName = v.Agent != null ? v.Agent.FullName : "Unassigned",
                })
                .ToListAsync();

            return Ok(new
            {
                p.Id,
                p.PropertyCode,
                p.Title,
                p.ProjectName,
                p.PropertyType,
                p.TransactionType,
                p.Locality,
                p.City,
                p.Pincode,
                p.Address,
                p.ReraNumber,
                p.CarpetAreaSqft,
                p.BuiltupAreaSqft,
                p.PlotAreaSqft,
                p.BhkConfig,
                p.AskingPrice,
                p.PricePerSqft,
                p.IsNegotiable,
                p.OwnerContactId,
                ownerName = p.OwnerContact != null ? (p.OwnerContact.FirstName + " " + p.OwnerContact.LastName).Trim() : p.OwnerName,
                ownerMobile = p.OwnerContact != null ? p.OwnerContact.Mobile : null,
                p.Status,
                p.AssignedAgentId,
                assignedAgentName = p.AssignedAgent != null ? p.AssignedAgent.FullName : null,
                p.Facing,
                p.FloorNumber,
                p.PossessionStatus,
                p.Description,
                p.CreatedAt,
                p.UpdatedAt,
                p.AgencyId,
                p.Bedrooms,
                p.Bathrooms,
                p.AreaUnit,
                p.ListingAs,
                p.Deposit,
                p.PropertyStatus,
                p.AvailableFrom,
                p.ShopType,
                p.IdealFor,
                p.SharingOccupancy,
                p.PlotLength,
                p.PlotBreadth,
                p.IsUnderLoan,
                p.Furnishing,
                p.PreferredGender,
                p.PreferredTenantType,
                p.GateClosingTime,
                p.PgRoomCleaning,
                p.PgLaundry,
                p.PgWarden,
                p.PgMess,
                p.PgParking,
                p.RuleNoSmoking,
                p.RuleNoDrinking,
                p.RuleNoNonVeg,
                p.OtherRules,
                p.FloorsAllowed,
                p.HasFencing,
                p.RoadConnected,
                p.FencingPresent,
                p.ElectricityAvailable,
                p.DrainageProvision,
                p.IsFollowupDone,
                p.Amenities,
                p.NearbyLandmarks,
                p.BrokerFollowupNotes,
                p.Document712,
                p.State,
                p.District,
                p.DemarcationData,
                p.DemarcationKml,
                primaryImageUrl = p.PrimaryImageUrl
                                  ?? p.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
                                  ?? p.Media.Select(m => m.Url).FirstOrDefault(),
                media = p.Media
                    .OrderByDescending(m => m.IsPrimary)
                    .ThenBy(m => m.Id)
                    .Select(m => new
                    {
                        m.Id,
                        m.PropertyId,
                        m.MediaType,
                        m.Title,
                        m.Url,
                        m.IsPrimary,
                        m.CreatedAt,
                    })
                    .ToList(),
                matchedLeads = matchingLeads,
                siteVisits = scheduledVisits,
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] PropertyUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.create");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Property title is required.");

            AuditUserValidation.SetAuditUser(_db, userId);

            var year = DateTime.UtcNow.Year;
            var prefix = $"PRP-{year}-";
            var existingCount = await _db.Properties.CountAsync(p => p.PropertyCode.StartsWith(prefix));
            var code = $"{prefix}{(existingCount + 1):D4}";
            while (await _db.Properties.AnyAsync(p => p.PropertyCode == code))
            {
                existingCount++;
                code = $"{prefix}{(existingCount + 1):D4}";
            }

            var entity = new Property
            {
                PropertyCode = code,
                Title = dto.Title.Trim(),
                ProjectName = dto.ProjectName?.Trim() ?? string.Empty,
                PropertyType = string.IsNullOrWhiteSpace(dto.PropertyType) ? "Flat" : dto.PropertyType.Trim(),
                TransactionType = string.IsNullOrWhiteSpace(dto.TransactionType) ? "Buy" : dto.TransactionType.Trim(),
                Locality = dto.Locality?.Trim() ?? string.Empty,
                City = dto.City?.Trim() ?? string.Empty,
                Pincode = dto.Pincode?.Trim() ?? string.Empty,
                Address = dto.Address?.Trim() ?? string.Empty,
                ReraNumber = dto.ReraNumber?.Trim() ?? string.Empty,
                CarpetAreaSqft = dto.CarpetAreaSqft,
                BuiltupAreaSqft = dto.BuiltupAreaSqft,
                PlotAreaSqft = dto.PlotAreaSqft,
                BhkConfig = dto.BhkConfig?.Trim() ?? string.Empty,
                AskingPrice = dto.AskingPrice,
                PricePerSqft = dto.PricePerSqft ?? ComputePricePerSqft(dto.AskingPrice, dto.BuiltupAreaSqft ?? dto.CarpetAreaSqft ?? dto.PlotAreaSqft),
                IsNegotiable = dto.IsNegotiable,
                OwnerContactId = dto.OwnerContactId,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Available" : dto.Status.Trim(),
                AssignedAgentId = dto.AssignedAgentId ?? userId,
                Description = dto.Description?.Trim() ?? string.Empty,
                Facing = dto.Facing?.Trim() ?? string.Empty,
                FloorNumber = dto.FloorNumber?.Trim() ?? string.Empty,
                PossessionStatus = dto.PossessionStatus?.Trim() ?? string.Empty,
                AgencyId = dto.AgencyId ?? 1,
                Bedrooms = dto.Bedrooms ?? 0,
                Bathrooms = dto.Bathrooms ?? 0,
                AreaUnit = string.IsNullOrWhiteSpace(dto.AreaUnit) ? "Sq.ft" : dto.AreaUnit.Trim(),
                ListingAs = string.IsNullOrWhiteSpace(dto.ListingAs) ? "Direct" : dto.ListingAs.Trim(),
                OwnerName = dto.OwnerName?.Trim(),
                Deposit = dto.Deposit,
                PropertyStatus = dto.PropertyStatus?.Trim(),
                AvailableFrom = dto.AvailableFrom,
                ShopType = dto.ShopType?.Trim(),
                IdealFor = dto.IdealFor?.Trim(),
                SharingOccupancy = dto.SharingOccupancy,
                PlotLength = dto.PlotLength,
                PlotBreadth = dto.PlotBreadth,
                IsUnderLoan = dto.IsUnderLoan ?? false,
                Furnishing = dto.Furnishing,
                PreferredGender = dto.PreferredGender,
                PreferredTenantType = dto.PreferredTenantType,
                GateClosingTime = dto.GateClosingTime?.Trim(),
                PgRoomCleaning = dto.PgRoomCleaning ?? false,
                PgLaundry = dto.PgLaundry ?? false,
                PgWarden = dto.PgWarden ?? false,
                PgMess = dto.PgMess ?? false,
                PgParking = dto.PgParking ?? false,
                RuleNoSmoking = dto.RuleNoSmoking ?? false,
                RuleNoDrinking = dto.RuleNoDrinking ?? false,
                RuleNoNonVeg = dto.RuleNoNonVeg ?? false,
                OtherRules = dto.OtherRules?.Trim() ?? string.Empty,
                FloorsAllowed = dto.FloorsAllowed,
                HasFencing = dto.HasFencing ?? false,
                RoadConnected = dto.RoadConnected ?? false,
                FencingPresent = dto.FencingPresent ?? false,
                ElectricityAvailable = dto.ElectricityAvailable ?? false,
                DrainageProvision = dto.DrainageProvision ?? false,
                IsFollowupDone = dto.IsFollowupDone ?? false,
                Amenities = string.IsNullOrWhiteSpace(dto.Amenities) ? "[]" : dto.Amenities,
                NearbyLandmarks = dto.NearbyLandmarks?.Trim() ?? string.Empty,
                BrokerFollowupNotes = dto.BrokerFollowupNotes?.Trim() ?? string.Empty,
                Document712 = dto.Document712?.Trim(),
                PrimaryImageUrl = !string.IsNullOrWhiteSpace(dto.PrimaryImageUrl)
                    ? dto.PrimaryImageUrl.Trim()
                    : dto.Media?.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Url))?.Url?.Trim(),
                State = dto.State?.Trim(),
                District = dto.District?.Trim(),
                DemarcationData = dto.DemarcationData,
                DemarcationKml = dto.DemarcationKml,
                IsActive = true,
            };

            if (dto.Media != null)
            {
                foreach (var m in dto.Media.Where(m => !string.IsNullOrWhiteSpace(m.Url)))
                {
                    entity.Media.Add(new PropertyMedia
                    {
                        MediaType = string.IsNullOrWhiteSpace(m.MediaType) ? "Image" : m.MediaType.Trim(),
                        Title = m.Title?.Trim() ?? string.Empty,
                        Url = m.Url.Trim(),
                        IsPrimary = m.IsPrimary,
                    });
                }
            }

            await _db.Properties.AddAsync(entity);
            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, entity.PropertyCode, entity.Title, entity.Status });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] PropertyUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.edit");
            if (err != null) return err;
            if (dto == null)
                return BadRequest("Property payload is required.");

            var entity = await _db.Properties.Include(p => p.Media).FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);

            // Allow partial follow-up updates when Title is omitted by preserving existing core fields
            var isPartialUpdate = string.IsNullOrWhiteSpace(dto.Title);
            if (!isPartialUpdate)
            {
                entity.Title = dto.Title.Trim();
                entity.ProjectName = dto.ProjectName?.Trim() ?? string.Empty;
                entity.PropertyType = string.IsNullOrWhiteSpace(dto.PropertyType) ? entity.PropertyType : dto.PropertyType.Trim();
                entity.TransactionType = string.IsNullOrWhiteSpace(dto.TransactionType) ? entity.TransactionType : dto.TransactionType.Trim();
                entity.Locality = dto.Locality?.Trim() ?? string.Empty;
                entity.City = dto.City?.Trim() ?? string.Empty;
                entity.Pincode = dto.Pincode?.Trim() ?? string.Empty;
                entity.Address = dto.Address?.Trim() ?? string.Empty;
                entity.ReraNumber = dto.ReraNumber?.Trim() ?? string.Empty;
                entity.CarpetAreaSqft = dto.CarpetAreaSqft;
                entity.BuiltupAreaSqft = dto.BuiltupAreaSqft;
                entity.PlotAreaSqft = dto.PlotAreaSqft;
                entity.BhkConfig = dto.BhkConfig?.Trim() ?? string.Empty;
                entity.AskingPrice = dto.AskingPrice;
                entity.PricePerSqft = dto.PricePerSqft ?? ComputePricePerSqft(dto.AskingPrice, dto.BuiltupAreaSqft ?? dto.CarpetAreaSqft ?? dto.PlotAreaSqft);
                entity.IsNegotiable = dto.IsNegotiable;
                entity.OwnerContactId = dto.OwnerContactId;
                entity.AssignedAgentId = dto.AssignedAgentId;
                entity.Description = dto.Description?.Trim() ?? string.Empty;
                entity.Facing = dto.Facing?.Trim() ?? string.Empty;
                entity.FloorNumber = dto.FloorNumber?.Trim() ?? string.Empty;
                entity.PossessionStatus = dto.PossessionStatus?.Trim() ?? string.Empty;
            }
            else if (!string.IsNullOrWhiteSpace(dto.FloorNumber))
            {
                entity.FloorNumber = dto.FloorNumber.Trim();
            }

            if (!string.IsNullOrWhiteSpace(dto.Status)) entity.Status = dto.Status.Trim();

            if (dto.AgencyId.HasValue) entity.AgencyId = dto.AgencyId.Value;
            if (dto.Bedrooms.HasValue) entity.Bedrooms = dto.Bedrooms.Value;
            if (dto.Bathrooms.HasValue) entity.Bathrooms = dto.Bathrooms.Value;
            if (!string.IsNullOrWhiteSpace(dto.AreaUnit)) entity.AreaUnit = dto.AreaUnit.Trim();
            if (!string.IsNullOrWhiteSpace(dto.ListingAs)) entity.ListingAs = dto.ListingAs.Trim();
            if (dto.OwnerName != null) entity.OwnerName = dto.OwnerName.Trim();
            if (dto.Deposit.HasValue) entity.Deposit = dto.Deposit;
            if (dto.PropertyStatus != null) entity.PropertyStatus = dto.PropertyStatus.Trim();
            if (dto.AvailableFrom.HasValue) entity.AvailableFrom = dto.AvailableFrom;
            if (dto.ShopType != null) entity.ShopType = dto.ShopType.Trim();
            if (dto.IdealFor != null) entity.IdealFor = dto.IdealFor.Trim();
            if (dto.SharingOccupancy.HasValue) entity.SharingOccupancy = dto.SharingOccupancy;
            if (dto.PlotLength.HasValue) entity.PlotLength = dto.PlotLength;
            if (dto.PlotBreadth.HasValue) entity.PlotBreadth = dto.PlotBreadth;
            if (dto.IsUnderLoan.HasValue) entity.IsUnderLoan = dto.IsUnderLoan.Value;
            if (dto.Furnishing.HasValue || isPartialUpdate) entity.Furnishing = dto.Furnishing;
            if (dto.PreferredGender.HasValue || isPartialUpdate) entity.PreferredGender = dto.PreferredGender;
            if (dto.PreferredTenantType.HasValue || isPartialUpdate) entity.PreferredTenantType = dto.PreferredTenantType;
            if (dto.GateClosingTime != null || isPartialUpdate) entity.GateClosingTime = dto.GateClosingTime?.Trim();
            if (dto.PgRoomCleaning.HasValue) entity.PgRoomCleaning = dto.PgRoomCleaning.Value;
            if (dto.PgLaundry.HasValue) entity.PgLaundry = dto.PgLaundry.Value;
            if (dto.PgWarden.HasValue) entity.PgWarden = dto.PgWarden.Value;
            if (dto.PgMess.HasValue) entity.PgMess = dto.PgMess.Value;
            if (dto.PgParking.HasValue) entity.PgParking = dto.PgParking.Value;
            if (dto.RuleNoSmoking.HasValue) entity.RuleNoSmoking = dto.RuleNoSmoking.Value;
            if (dto.RuleNoDrinking.HasValue) entity.RuleNoDrinking = dto.RuleNoDrinking.Value;
            if (dto.RuleNoNonVeg.HasValue) entity.RuleNoNonVeg = dto.RuleNoNonVeg.Value;
            if (dto.OtherRules != null) entity.OtherRules = dto.OtherRules.Trim();
            if (dto.FloorsAllowed.HasValue || isPartialUpdate) entity.FloorsAllowed = dto.FloorsAllowed;
            if (dto.HasFencing.HasValue) entity.HasFencing = dto.HasFencing.Value;
            if (dto.RoadConnected.HasValue) entity.RoadConnected = dto.RoadConnected.Value;
            if (dto.FencingPresent.HasValue) entity.FencingPresent = dto.FencingPresent.Value;
            if (dto.ElectricityAvailable.HasValue) entity.ElectricityAvailable = dto.ElectricityAvailable.Value;
            if (dto.DrainageProvision.HasValue) entity.DrainageProvision = dto.DrainageProvision.Value;
            if (dto.IsFollowupDone.HasValue) entity.IsFollowupDone = dto.IsFollowupDone.Value;
            if (dto.Amenities != null) entity.Amenities = dto.Amenities;
            if (dto.NearbyLandmarks != null) entity.NearbyLandmarks = dto.NearbyLandmarks.Trim();
            if (dto.BrokerFollowupNotes != null) entity.BrokerFollowupNotes = dto.BrokerFollowupNotes.Trim();
            if (dto.Document712 != null) entity.Document712 = dto.Document712.Trim();
            if (dto.PrimaryImageUrl != null) entity.PrimaryImageUrl = dto.PrimaryImageUrl.Trim();
            if (dto.State != null) entity.State = dto.State.Trim();
            if (dto.District != null) entity.District = dto.District.Trim();
            if (dto.DemarcationData != null) entity.DemarcationData = dto.DemarcationData;
            if (dto.DemarcationKml != null) entity.DemarcationKml = dto.DemarcationKml;

            if (dto.Media != null)
            {
                _db.PropertyMedias.RemoveRange(entity.Media);
                foreach (var m in dto.Media.Where(m => !string.IsNullOrWhiteSpace(m.Url)))
                {
                    entity.Media.Add(new PropertyMedia
                    {
                        MediaType = string.IsNullOrWhiteSpace(m.MediaType) ? "Image" : m.MediaType.Trim(),
                        Title = m.Title?.Trim() ?? string.Empty,
                        Url = m.Url.Trim(),
                        IsPrimary = m.IsPrimary,
                    });
                }
                if (string.IsNullOrWhiteSpace(dto.PrimaryImageUrl))
                {
                    entity.PrimaryImageUrl = dto.Media.FirstOrDefault(m => m.IsPrimary && !string.IsNullOrWhiteSpace(m.Url))?.Url?.Trim()
                        ?? dto.Media.FirstOrDefault(m => !string.IsNullOrWhiteSpace(m.Url))?.Url?.Trim()
                        ?? entity.PrimaryImageUrl;
                }
            }

            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, entity.PropertyCode, entity.Title, entity.Status });
        }

        [HttpPost("{id:int}/media")]
        public async Task<IActionResult> AddMedia(int id, [FromQuery] int userId, [FromBody] PropertyMediaUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.edit");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Url)) return BadRequest("Media URL is required.");

            if (!await _db.Properties.AnyAsync(p => p.Id == id && p.IsActive)) return NotFound();

            var media = new PropertyMedia
            {
                PropertyId = id,
                MediaType = string.IsNullOrWhiteSpace(dto.MediaType) ? "Image" : dto.MediaType.Trim(),
                Title = dto.Title?.Trim() ?? string.Empty,
                Url = dto.Url.Trim(),
                IsPrimary = dto.IsPrimary,
            };
            await _db.PropertyMedias.AddAsync(media);
            await _db.SaveChangesAsync();
            return Ok(media);
        }

        [HttpDelete("{id:int}/media/{mediaId:int}")]
        public async Task<IActionResult> RemoveMedia(int id, int mediaId, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.edit");
            if (err != null) return err;

            var media = await _db.PropertyMedias.FirstOrDefaultAsync(m => m.Id == mediaId && m.PropertyId == id);
            if (media == null) return NotFound();
            _db.PropertyMedias.Remove(media);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.delete");
            if (err != null) return err;

            var entity = await _db.Properties.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("/api/matches")]
        public async Task<IActionResult> GetMatches([FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "properties.view");
            if (err != null) return err;

            var props = await _db.Properties.AsNoTracking()
                .Include(p => p.Media)
                .Where(p => p.IsActive && p.Status == "Available")
                .OrderByDescending(p => p.Id)
                .ToListAsync();

            var leadsBase = _db.Leads.AsNoTracking()
                .Include(l => l.LeadOwner)
                .Where(l => l.IsActive && l.Status != "Lost" && l.Status != "Converted");
            var scopedLeads = await (await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(_db, _rbac, userId, leadsBase))
                .OrderByDescending(l => l.Id)
                .ToListAsync();

            var result = props.Select(p =>
            {
                var matched = scopedLeads.Where(l =>
                {
                    if ((l.PropertyId ?? l.MatchedPropertyId) is int lpId && lpId > 0 && lpId != p.Id)
                        return false;

                    var sameTx = string.Equals(l.LookingFor, p.TransactionType, StringComparison.OrdinalIgnoreCase);
                    if (!sameTx) return false;

                    if (p.AskingPrice > 0 && (l.BudgetMin.HasValue || l.BudgetMax.HasValue))
                    {
                        if (l.BudgetMin.HasValue && p.AskingPrice < l.BudgetMin.Value * 0.85m) return false;
                        if (l.BudgetMax.HasValue && p.AskingPrice > l.BudgetMax.Value * 1.15m) return false;
                    }
                    return true;
                }).Select(l => new
                {
                    l.Id,
                    name = (l.FirstName + " " + l.LastName).Trim(),
                    phone = l.Mobile,
                    email = l.Email,
                    lookingFor = l.LookingFor,
                    wants_rental = string.Equals(l.LookingFor, "Rent", StringComparison.OrdinalIgnoreCase),
                    budgetMin = l.BudgetMin,
                    budgetMax = l.BudgetMax,
                    location = l.PreferredLocations,
                    status = l.Status,
                    priority = l.Priority ?? "Medium",
                    leadOwnerId = l.LeadOwnerId,
                    leadOwnerName = l.LeadOwner != null ? l.LeadOwner.FullName : "Unassigned",
                }).ToList();

                return new
                {
                    p.Id,
                    p.PropertyCode,
                    p.Title,
                    p.PropertyType,
                    p.TransactionType,
                    p.Locality,
                    p.City,
                    p.AskingPrice,
                    p.CarpetAreaSqft,
                    p.PlotAreaSqft,
                    p.BuiltupAreaSqft,
                    p.Status,
                    primaryImageUrl = p.PrimaryImageUrl
                        ?? p.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
                        ?? p.Media.Select(m => m.Url).FirstOrDefault(),
                    matchedLeads = matched
                };
            })
            .Where(x => x.matchedLeads.Count > 0)
            .ToList();

            return Ok(result);
        }

        [HttpGet("{id:int}/demarcation")]
        public async Task<IActionResult> GetDemarcation(int id, [FromQuery] int? userId = null)
        {
            if (userId is int uid && uid > 0)
            {
                var err = await AuditUserValidation.ValidateAuditUserAsync(_db, uid);
                if (err != null) return err;
            }

            var prop = await _db.Properties.AsNoTracking()
                .Where(p => p.Id == id && p.IsActive)
                .Select(p => new { p.Id, p.Title, p.Locality, p.City, p.DemarcationData })
                .FirstOrDefaultAsync();

            if (prop == null) return NotFound();

            object? parsed = null;
            if (!string.IsNullOrWhiteSpace(prop.DemarcationData))
            {
                try
                {
                    parsed = JsonSerializer.Deserialize<JsonElement>(prop.DemarcationData);
                }
                catch
                {
                    parsed = null;
                }
            }

            return Ok(new
            {
                success = true,
                propertyId = prop.Id,
                title = prop.Title,
                location = string.Join(", ", new[] { prop.Locality, prop.City }.Where(s => !string.IsNullOrWhiteSpace(s))),
                data = parsed
            });
        }

        [HttpPost("{id:int}/demarcation")]
        public async Task<IActionResult> SaveDemarcation(int id, [FromQuery] int? userId, [FromBody] JsonElement payload)
        {
            if (userId is int uid && uid > 0)
            {
                var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, uid, "properties.edit");
                if (err != null) return err;
                AuditUserValidation.SetAuditUser(_db, uid);
            }

            var entity = await _db.Properties.FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (entity == null) return NotFound();

            var rawJson = payload.ValueKind == JsonValueKind.Undefined ? "{}" : payload.GetRawText();
            entity.DemarcationData = rawJson;
            entity.DemarcationKml = BuildDemarcationKml(entity, payload);
            await _db.SaveChangesAsync();

            return Ok(new { success = true, id = entity.Id, data = payload });
        }

        [HttpGet("{id:int}/demarcation/kml")]
        public async Task<IActionResult> GetDemarcationKml(int id)
        {
            var entity = await _db.Properties.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (entity == null) return NotFound();

            var kml = entity.DemarcationKml;
            if (string.IsNullOrWhiteSpace(kml) && !string.IsNullOrWhiteSpace(entity.DemarcationData))
            {
                try
                {
                    using var doc = JsonDocument.Parse(entity.DemarcationData);
                    kml = BuildDemarcationKml(entity, doc.RootElement);
                }
                catch
                {
                    kml = null;
                }
            }

            if (string.IsNullOrWhiteSpace(kml))
                return NotFound("No plot boundary demarcation recorded for this property.");

            var bytes = Encoding.UTF8.GetBytes(kml);
            return File(bytes, "application/vnd.google-earth.kml+xml", $"property-{id}-demarcation.kml");
        }

        [HttpGet("/demarcation/view/{id:int}")]
        public IActionResult DemarcationViewPage(int id)
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "demarcation", "view.html");
            return System.IO.File.Exists(path) ? PhysicalFile(path, "text/html") : NotFound();
        }

        [HttpGet("/demarcation/draw/{id:int}")]
        public IActionResult DemarcationDrawPage(int id)
        {
            var path = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "demarcation", "draw.html");
            return System.IO.File.Exists(path) ? PhysicalFile(path, "text/html") : NotFound();
        }

        private static string? BuildDemarcationKml(Property prop, JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("points", out var ptsEl) || ptsEl.ValueKind != JsonValueKind.Array)
                return null;

            var coords = new List<string>();
            string? firstCoord = null;
            foreach (var pt in ptsEl.EnumerateArray())
            {
                if (pt.TryGetProperty("lng", out var lngEl) && pt.TryGetProperty("lat", out var latEl))
                {
                    var coord = $"{lngEl.GetDouble()},{latEl.GetDouble()},0";
                    firstCoord ??= coord;
                    coords.Add(coord);
                }
            }
            if (coords.Count < 3 || firstCoord == null) return null;
            coords.Add(firstCoord);

            var title = WebUtility.HtmlEncode(prop.Title ?? "Plot Demarcation");
            return $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<kml xmlns=""http://www.opengis.net/kml/2.2"">
  <Document>
    <name>{title} - Boundary Demarcation</name>
    <Placemark>
      <name>{title}</name>
      <Polygon>
        <extrude>1</extrude>
        <altitudeMode>clampToGround</altitudeMode>
        <outerBoundaryIs>
          <LinearRing>
            <coordinates>{string.Join(" ", coords)}</coordinates>
          </LinearRing>
        </outerBoundaryIs>
      </Polygon>
    </Placemark>
  </Document>
</kml>";
        }

        private static decimal? ComputePricePerSqft(decimal price, decimal? area)
        {
            if (price <= 0 || !area.HasValue || area.Value <= 0) return null;
            return Math.Round(price / area.Value, 2);
        }
    }
}
