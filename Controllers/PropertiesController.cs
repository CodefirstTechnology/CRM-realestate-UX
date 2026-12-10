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
                    ownerName = p.OwnerContact != null ? (p.OwnerContact.FirstName + " " + p.OwnerContact.LastName).Trim() : null,
                    ownerMobile = p.OwnerContact != null ? p.OwnerContact.Mobile : null,
                    p.Status,
                    p.AssignedAgentId,
                    assignedAgentName = p.AssignedAgent != null ? p.AssignedAgent.FullName : null,
                    p.Facing,
                    p.FloorNumber,
                    p.PossessionStatus,
                    p.Description,
                    p.CreatedAt,
                    primaryImageUrl = p.Media.Where(m => m.IsPrimary).Select(m => m.Url).FirstOrDefault()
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
                ownerName = p.OwnerContact != null ? (p.OwnerContact.FirstName + " " + p.OwnerContact.LastName).Trim() : null,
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
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Property title is required.");

            var entity = await _db.Properties.Include(p => p.Media).FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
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
            if (!string.IsNullOrWhiteSpace(dto.Status)) entity.Status = dto.Status.Trim();
            entity.AssignedAgentId = dto.AssignedAgentId;
            entity.Description = dto.Description?.Trim() ?? string.Empty;
            entity.Facing = dto.Facing?.Trim() ?? string.Empty;
            entity.FloorNumber = dto.FloorNumber?.Trim() ?? string.Empty;
            entity.PossessionStatus = dto.PossessionStatus?.Trim() ?? string.Empty;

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

        private static decimal? ComputePricePerSqft(decimal price, decimal? area)
        {
            if (price <= 0 || !area.HasValue || area.Value <= 0) return null;
            return Math.Round(price / area.Value, 2);
        }
    }
}
