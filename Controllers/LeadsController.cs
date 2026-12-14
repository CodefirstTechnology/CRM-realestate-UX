using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/leads")]
    [ApiController]
    public class LeadsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;
        private readonly IWebhookLeadIngestionService _ingestion;

        public LeadsController(RealEstateDbContext db, IRbacService rbac, IWebhookLeadIngestionService ingestion)
        {
            _db = db;
            _rbac = rbac;
            _ingestion = ingestion;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int userId,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null,
            [FromQuery] string? leadSource = null,
            [FromQuery] string? lookingFor = null,
            [FromQuery] int? ownerId = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.view");
            if (err != null) return err;

            var baseQ = _db.Leads.AsNoTracking().Include(l => l.LeadOwner).Where(l => l.IsActive);
            var scoped = await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(_db, _rbac, userId, baseQ);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                scoped = scoped.Where(l =>
                    l.FirstName.ToLower().Contains(term) ||
                    l.LastName.ToLower().Contains(term) ||
                    l.Mobile.ToLower().Contains(term) ||
                    l.Email.ToLower().Contains(term) ||
                    l.PreferredLocations.ToLower().Contains(term) ||
                    l.CampaignName.ToLower().Contains(term));
            }
            if (!string.IsNullOrWhiteSpace(status))
                scoped = scoped.Where(l => l.Status.ToLower() == status.Trim().ToLower());
            if (!string.IsNullOrWhiteSpace(leadSource))
                scoped = scoped.Where(l => l.LeadSource.ToLower() == leadSource.Trim().ToLower());
            if (!string.IsNullOrWhiteSpace(lookingFor))
                scoped = scoped.Where(l => l.LookingFor.ToLower() == lookingFor.Trim().ToLower());
            if (ownerId is > 0)
                scoped = scoped.Where(l => l.LeadOwnerId == ownerId);

            var rows = await scoped.OrderByDescending(l => l.Id)
                .Select(l => new
                {
                    l.Id,
                    leadCode = $"L{l.Id:D4}",
                    l.FirstName,
                    l.LastName,
                    fullName = (l.FirstName + " " + l.LastName).Trim(),
                    l.Mobile,
                    l.Email,
                    l.LookingFor,
                    l.PreferredPropertyType,
                    l.PreferredLocations,
                    l.BudgetMin,
                    l.BudgetMax,
                    l.PreferredBhk,
                    l.LeadSource,
                    l.CampaignName,
                    l.Platform,
                    l.PurchaseTimeline,
                    l.BuyerPurpose,
                    l.FinancingType,
                    l.PreferredVisitSlot,
                    l.MatchedPropertyId,
                    l.PropertyId,
                    l.AgencyId,
                    l.ClientType,
                    l.Priority,
                    l.State,
                    l.District,
                    l.City,
                    l.HandledByBrokerId,
                    l.ProgressHistory,
                    l.FreeReplyWindowExpiresAt,
                    l.Status,
                    l.LostReason,
                    l.LeadOwnerId,
                    leadOwnerName = l.LeadOwner != null ? l.LeadOwner.FullName : "Unassigned",
                    l.NextFollowupAt,
                    l.Notes,
                    l.CreatedAt,
                    l.UpdatedAt,
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.view");
            if (err != null) return err;

            var lead = await _db.Leads.AsNoTracking()
                .Include(l => l.LeadOwner)
                .Include(l => l.MatchedProperty)
                .FirstOrDefaultAsync(l => l.Id == id && l.IsActive);
            if (lead == null) return NotFound();

            // Matching Available Properties
            var propQuery = _db.Properties.AsNoTracking()
                .Where(p => p.IsActive && p.Status == "Available")
                .Where(p => p.TransactionType.ToLower() == lead.LookingFor.ToLower());

            if (!string.IsNullOrWhiteSpace(lead.PreferredPropertyType))
                propQuery = propQuery.Where(p => p.PropertyType.ToLower() == lead.PreferredPropertyType.ToLower());

            if (lead.BudgetMin.HasValue)
                propQuery = propQuery.Where(p => p.AskingPrice >= lead.BudgetMin.Value * 0.85m);
            if (lead.BudgetMax.HasValue)
                propQuery = propQuery.Where(p => p.AskingPrice <= lead.BudgetMax.Value * 1.15m);

            var preferredLocTokens = (lead.PreferredLocations ?? "")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(x => x.ToLower())
                .ToList();

            var candidateProps = await propQuery.OrderByDescending(p => p.Id).Take(25).ToListAsync();
            var matchingProperties = candidateProps
                .OrderByDescending(p => preferredLocTokens.Any(loc => p.Locality.ToLower().Contains(loc) || p.City.ToLower().Contains(loc)))
                .ThenByDescending(p => string.IsNullOrEmpty(lead.PreferredBhk) || p.BhkConfig.ToLower().Contains(lead.PreferredBhk.ToLower()))
                .Take(10)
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
                    p.BhkConfig,
                    p.CarpetAreaSqft,
                    p.AskingPrice,
                    p.Status,
                    localityMatch = preferredLocTokens.Any(loc => p.Locality.ToLower().Contains(loc) || p.City.ToLower().Contains(loc)),
                })
                .ToList();

            var activities = await _db.ActivityLogs.AsNoTracking()
                .Where(a => a.EntityType == "lead" && a.EntityId == id)
                .OrderByDescending(a => a.CreatedAt)
                .Take(50)
                .ToListAsync();

            var siteVisits = await _db.SiteVisits.AsNoTracking()
                .Include(v => v.Property)
                .Include(v => v.Agent)
                .Where(v => v.IsActive && v.LeadId == id)
                .OrderByDescending(v => v.ScheduledAt)
                .Select(v => new
                {
                    v.Id,
                    v.VisitCode,
                    v.PropertyId,
                    propertyTitle = v.Property.Title,
                    propertyCode = v.Property.PropertyCode,
                    locality = v.Property.Locality,
                    v.ScheduledAt,
                    v.VisitStatus,
                    v.BuyerInterest,
                    v.FeedbackNotes,
                    agentName = v.Agent != null ? v.Agent.FullName : "Unassigned",
                })
                .ToListAsync();

            var whatsappMessages = await _db.WhatsAppMessages.AsNoTracking()
                .Include(m => m.SentByUser)
                .Where(m => m.LeadId == id)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new
                {
                    m.Id,
                    m.LeadId,
                    m.WaMessageId,
                    m.Direction,
                    m.MessageType,
                    m.Body,
                    m.MediaUrl,
                    m.DeliveryStatus,
                    m.SentByUserId,
                    sentByUserName = m.SentByUser != null ? m.SentByUser.FullName : null,
                    m.CreatedAt,
                })
                .ToListAsync();

            var nowUtc = DateTime.UtcNow;

            return Ok(new
            {
                lead.Id,
                leadCode = $"L{lead.Id:D4}",
                lead.FirstName,
                lead.LastName,
                fullName = (lead.FirstName + " " + lead.LastName).Trim(),
                lead.Mobile,
                lead.Email,
                lead.LookingFor,
                lead.PreferredPropertyType,
                lead.PreferredLocations,
                lead.BudgetMin,
                lead.BudgetMax,
                lead.PreferredBhk,
                lead.LeadSource,
                lead.CampaignName,
                lead.ExternalLeadId,
                lead.Platform,
                lead.AdId,
                lead.AdName,
                lead.AdsetId,
                lead.AdsetName,
                lead.FormId,
                lead.FormName,
                lead.MatchedPropertyId,
                lead.PropertyId,
                lead.AgencyId,
                lead.ClientType,
                lead.Priority,
                lead.State,
                lead.District,
                lead.City,
                lead.HandledByBrokerId,
                lead.ProgressHistory,
                matchedPropertyCode = lead.MatchedProperty != null ? lead.MatchedProperty.PropertyCode : null,
                matchedPropertyTitle = lead.MatchedProperty != null ? lead.MatchedProperty.Title : null,
                lead.RawFormAnswersJson,
                lead.PurchaseTimeline,
                lead.BuyerPurpose,
                lead.FinancingType,
                lead.PreferredVisitSlot,
                lead.WaId,
                lead.WaProfileName,
                lead.ReferralSourceUrl,
                lead.ReferralHeadline,
                lead.FreeReplyWindowExpiresAt,
                isFreeReplyWindowActive = lead.FreeReplyWindowExpiresAt.HasValue && lead.FreeReplyWindowExpiresAt.Value > nowUtc,
                lead.Status,
                lead.LostReason,
                lead.LeadOwnerId,
                leadOwnerName = lead.LeadOwner != null ? lead.LeadOwner.FullName : "Unassigned",
                lead.NextFollowupAt,
                lead.Notes,
                lead.CreatedAt,
                lead.UpdatedAt,
                matchingProperties,
                activities,
                siteVisits,
                whatsappMessages,
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] LeadUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.create");
            if (err != null) return err;
            if (dto == null || (string.IsNullOrWhiteSpace(dto.FirstName) && string.IsNullOrWhiteSpace(dto.Mobile)))
                return BadRequest("Buyer name or mobile number is required.");

            if (string.Equals(dto.Status?.Trim(), "Lost", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(dto.LostReason))
                return BadRequest("Lost reason is mandatory when status is Lost.");

            AuditUserValidation.SetAuditUser(_db, userId);

            var linkedPropId = dto.PropertyId ?? dto.MatchedPropertyId;
            var entity = new Lead
            {
                FirstName = dto.FirstName?.Trim() ?? string.Empty,
                LastName = dto.LastName?.Trim() ?? string.Empty,
                Mobile = dto.Mobile?.Trim() ?? string.Empty,
                Email = dto.Email?.Trim() ?? string.Empty,
                LookingFor = string.IsNullOrWhiteSpace(dto.LookingFor) ? "Buy" : dto.LookingFor.Trim(),
                PreferredPropertyType = dto.PreferredPropertyType?.Trim() ?? string.Empty,
                PreferredLocations = dto.PreferredLocations?.Trim() ?? string.Empty,
                BudgetMin = dto.BudgetMin,
                BudgetMax = dto.BudgetMax,
                PreferredBhk = dto.PreferredBhk?.Trim() ?? string.Empty,
                LeadSource = string.IsNullOrWhiteSpace(dto.LeadSource) ? "Manual" : dto.LeadSource.Trim(),
                CampaignName = dto.CampaignName?.Trim() ?? string.Empty,
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "New" : dto.Status.Trim(),
                LostReason = dto.LostReason?.Trim() ?? string.Empty,
                LeadOwnerId = dto.LeadOwnerId ?? userId,
                NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime(),
                PurchaseTimeline = dto.PurchaseTimeline?.Trim() ?? string.Empty,
                BuyerPurpose = dto.BuyerPurpose?.Trim() ?? string.Empty,
                FinancingType = dto.FinancingType?.Trim() ?? string.Empty,
                PreferredVisitSlot = dto.PreferredVisitSlot?.Trim() ?? string.Empty,
                MatchedPropertyId = linkedPropId,
                PropertyId = linkedPropId,
                AgencyId = dto.AgencyId ?? 1,
                ClientType = string.IsNullOrWhiteSpace(dto.ClientType) ? "Investor" : dto.ClientType.Trim(),
                Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Medium" : dto.Priority.Trim(),
                State = dto.State?.Trim(),
                District = dto.District?.Trim(),
                City = dto.City?.Trim(),
                HandledByBrokerId = dto.HandledByBrokerId,
                ProgressHistory = string.IsNullOrWhiteSpace(dto.ProgressHistory) ? "[]" : dto.ProgressHistory.Trim(),
                RawFormAnswersJson = "{}",
                Notes = dto.Notes?.Trim() ?? string.Empty,
                IsActive = true,
            };

            await _db.Leads.AddAsync(entity);
            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, leadCode = $"L{entity.Id:D4}", entity.Status });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] LeadUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.edit");
            if (err != null) return err;
            if (dto == null) return BadRequest();

            if (string.Equals(dto.Status?.Trim(), "Lost", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(dto.LostReason))
                return BadRequest("Lost reason is mandatory when status is Lost.");

            var entity = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id && l.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.FirstName = dto.FirstName?.Trim() ?? string.Empty;
            entity.LastName = dto.LastName?.Trim() ?? string.Empty;
            entity.Mobile = dto.Mobile?.Trim() ?? string.Empty;
            entity.Email = dto.Email?.Trim() ?? string.Empty;
            entity.LookingFor = string.IsNullOrWhiteSpace(dto.LookingFor) ? entity.LookingFor : dto.LookingFor.Trim();
            entity.PreferredPropertyType = dto.PreferredPropertyType?.Trim() ?? string.Empty;
            entity.PreferredLocations = dto.PreferredLocations?.Trim() ?? string.Empty;
            entity.BudgetMin = dto.BudgetMin;
            entity.BudgetMax = dto.BudgetMax;
            entity.PreferredBhk = dto.PreferredBhk?.Trim() ?? string.Empty;
            entity.LeadSource = string.IsNullOrWhiteSpace(dto.LeadSource) ? entity.LeadSource : dto.LeadSource.Trim();
            entity.CampaignName = dto.CampaignName?.Trim() ?? string.Empty;
            entity.Status = string.IsNullOrWhiteSpace(dto.Status) ? entity.Status : dto.Status.Trim();
            entity.LostReason = dto.LostReason?.Trim() ?? string.Empty;
            entity.LeadOwnerId = dto.LeadOwnerId;
            entity.NextFollowupAt = dto.NextFollowupAt?.ToUniversalTime();
            entity.PurchaseTimeline = dto.PurchaseTimeline?.Trim() ?? entity.PurchaseTimeline;
            entity.BuyerPurpose = dto.BuyerPurpose?.Trim() ?? entity.BuyerPurpose;
            entity.FinancingType = dto.FinancingType?.Trim() ?? entity.FinancingType;
            entity.PreferredVisitSlot = dto.PreferredVisitSlot?.Trim() ?? entity.PreferredVisitSlot;
            var linkedPropId = dto.PropertyId ?? dto.MatchedPropertyId ?? entity.MatchedPropertyId ?? entity.PropertyId;
            entity.MatchedPropertyId = linkedPropId;
            entity.PropertyId = linkedPropId;
            if (dto.AgencyId.HasValue) entity.AgencyId = dto.AgencyId.Value;
            if (!string.IsNullOrWhiteSpace(dto.ClientType)) entity.ClientType = dto.ClientType.Trim();
            if (!string.IsNullOrWhiteSpace(dto.Priority)) entity.Priority = dto.Priority.Trim();
            if (dto.State != null) entity.State = dto.State.Trim();
            if (dto.District != null) entity.District = dto.District.Trim();
            if (dto.City != null) entity.City = dto.City.Trim();
            if (dto.HandledByBrokerId.HasValue) entity.HandledByBrokerId = dto.HandledByBrokerId;
            if (!string.IsNullOrWhiteSpace(dto.ProgressHistory)) entity.ProgressHistory = dto.ProgressHistory.Trim();
            entity.Notes = dto.Notes?.Trim() ?? string.Empty;

            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, entity.Status });
        }

        [HttpPatch("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromQuery] int userId, [FromBody] LeadStatusUpdateDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.edit");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Status)) return BadRequest("Status is required.");

            var nextStatus = dto.Status.Trim();
            if (string.Equals(nextStatus, "Lost", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(dto.LostReason))
                return BadRequest("Lost reason is mandatory when status is Lost.");

            var entity = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id && l.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.Status = nextStatus;
            if (string.Equals(nextStatus, "Lost", StringComparison.OrdinalIgnoreCase))
                entity.LostReason = dto.LostReason!.Trim();
            else if (!string.IsNullOrWhiteSpace(dto.LostReason))
                entity.LostReason = dto.LostReason.Trim();

            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, entity.Status, entity.LostReason });
        }

        [HttpPatch("{id:int}/assign")]
        public async Task<IActionResult> AssignOwner(int id, [FromQuery] int userId, [FromBody] LeadAssignDto dto)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_db, _rbac, userId, "leads.assign", "leads.edit");
            if (err != null) return err;

            var entity = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id && l.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.LeadOwnerId = dto?.LeadOwnerId;
            await _db.SaveChangesAsync();
            return Ok(new { entity.Id, entity.LeadOwnerId });
        }

        [HttpPost("import")]
        public async Task<IActionResult> ImportLeads([FromQuery] int userId, IFormFile file)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_db, _rbac, userId, "leads.import", "leads.create");
            if (err != null) return err;
            if (file == null || file.Length == 0) return BadRequest("Upload a valid CSV or XLSX file.");

            AuditUserValidation.SetAuditUser(_db, userId);
            var imported = 0;
            var skipped = 0;
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();

            var rows = new List<LeadUpsertDto>();
            using var stream = file.OpenReadStream();

            if (ext == ".xlsx" || ext == ".xls")
            {
                using var wb = new XLWorkbook(stream);
                var ws = wb.Worksheets.First();
                var headerRow = ws.Row(1);
                var colMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var cell in headerRow.CellsUsed())
                {
                    colMap[cell.GetString().Trim()] = cell.Address.ColumnNumber;
                }

                foreach (var row in ws.RowsUsed().Skip(1))
                {
                    string GetCol(params string[] names)
                    {
                        foreach (var n in names)
                            if (colMap.TryGetValue(n, out var colIdx))
                                return row.Cell(colIdx).GetString().Trim();
                        return string.Empty;
                    }

                    decimal? GetDec(params string[] names)
                    {
                        var s = GetCol(names);
                        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;
                    }

                    rows.Add(new LeadUpsertDto
                    {
                        FirstName = GetCol("FirstName", "first_name", "Name"),
                        LastName = GetCol("LastName", "last_name"),
                        Mobile = GetCol("Mobile", "Phone", "mobile"),
                        Email = GetCol("Email", "email"),
                        LookingFor = GetCol("LookingFor", "looking_for"),
                        PreferredPropertyType = GetCol("PreferredPropertyType", "PropertyType"),
                        PreferredLocations = GetCol("PreferredLocations", "Location", "Locality"),
                        BudgetMin = GetDec("BudgetMin", "budget_min"),
                        BudgetMax = GetDec("BudgetMax", "budget_max"),
                        PreferredBhk = GetCol("PreferredBhk", "BHK"),
                        LeadSource = GetCol("LeadSource", "Source"),
                        CampaignName = GetCol("CampaignName", "Campaign"),
                        Notes = GetCol("Notes"),
                    });
                }
            }
            else
            {
                using var reader = new StreamReader(stream, Encoding.UTF8);
                using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture)
                {
                    HeaderValidated = null,
                    MissingFieldFound = null,
                });
                await csv.ReadAsync();
                csv.ReadHeader();
                while (await csv.ReadAsync())
                {
                    string Get(string name) => csv.TryGetField(name, out string? v) ? v?.Trim() ?? string.Empty : string.Empty;
                    decimal? GetD(string name) => decimal.TryParse(Get(name), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : null;

                    rows.Add(new LeadUpsertDto
                    {
                        FirstName = Get("FirstName") is { Length: > 0 } fn ? fn : Get("first_name"),
                        LastName = Get("LastName") is { Length: > 0 } ln ? ln : Get("last_name"),
                        Mobile = Get("Mobile") is { Length: > 0 } mb ? mb : Get("mobile"),
                        Email = Get("Email") is { Length: > 0 } em ? em : Get("email"),
                        LookingFor = Get("LookingFor"),
                        PreferredPropertyType = Get("PreferredPropertyType"),
                        PreferredLocations = Get("PreferredLocations"),
                        BudgetMin = GetD("BudgetMin"),
                        BudgetMax = GetD("BudgetMax"),
                        PreferredBhk = Get("PreferredBhk"),
                        LeadSource = Get("LeadSource"),
                        CampaignName = Get("CampaignName"),
                        Notes = Get("Notes"),
                    });
                }
            }

            foreach (var r in rows)
            {
                if (string.IsNullOrWhiteSpace(r.FirstName) && string.IsNullOrWhiteSpace(r.Mobile))
                {
                    skipped++;
                    continue;
                }

                await _db.Leads.AddAsync(new Lead
                {
                    FirstName = r.FirstName,
                    LastName = r.LastName,
                    Mobile = r.Mobile,
                    Email = r.Email,
                    LookingFor = string.IsNullOrWhiteSpace(r.LookingFor) ? "Buy" : r.LookingFor,
                    PreferredPropertyType = r.PreferredPropertyType,
                    PreferredLocations = r.PreferredLocations,
                    BudgetMin = r.BudgetMin,
                    BudgetMax = r.BudgetMax,
                    PreferredBhk = r.PreferredBhk,
                    LeadSource = string.IsNullOrWhiteSpace(r.LeadSource) ? "Manual" : r.LeadSource,
                    CampaignName = r.CampaignName,
                    Status = "New",
                    LeadOwnerId = userId,
                    Notes = r.Notes,
                    IsActive = true,
                });
                imported++;
            }

            await _db.SaveChangesAsync();
            return Ok(new { imported, skipped });
        }

        [HttpGet("export")]
        public async Task<IActionResult> ExportLeads([FromQuery] int userId, [FromQuery] string format = "xlsx")
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_db, _rbac, userId, "leads.export", "leads.view");
            if (err != null) return err;

            var baseQ = _db.Leads.AsNoTracking().Include(l => l.LeadOwner).Where(l => l.IsActive);
            var scoped = await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(_db, _rbac, userId, baseQ);
            var leads = await scoped.OrderByDescending(l => l.Id).ToListAsync();

            if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
            {
                using var ms = new MemoryStream();
                using (var writer = new StreamWriter(ms, Encoding.UTF8, leaveOpen: true))
                using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
                {
                    csv.WriteField("LeadCode"); csv.WriteField("FirstName"); csv.WriteField("LastName");
                    csv.WriteField("Mobile"); csv.WriteField("Email"); csv.WriteField("LookingFor");
                    csv.WriteField("PreferredPropertyType"); csv.WriteField("PreferredLocations");
                    csv.WriteField("BudgetMin"); csv.WriteField("BudgetMax"); csv.WriteField("PreferredBhk");
                    csv.WriteField("LeadSource"); csv.WriteField("Status"); csv.WriteField("Advisor");
                    await csv.NextRecordAsync();

                    foreach (var l in leads)
                    {
                        csv.WriteField($"L{l.Id:D4}"); csv.WriteField(l.FirstName); csv.WriteField(l.LastName);
                        csv.WriteField(l.Mobile); csv.WriteField(l.Email); csv.WriteField(l.LookingFor);
                        csv.WriteField(l.PreferredPropertyType); csv.WriteField(l.PreferredLocations);
                        csv.WriteField(l.BudgetMin); csv.WriteField(l.BudgetMax); csv.WriteField(l.PreferredBhk);
                        csv.WriteField(l.LeadSource); csv.WriteField(l.Status); csv.WriteField(l.LeadOwner?.FullName ?? "");
                        await csv.NextRecordAsync();
                    }
                }
                return File(ms.ToArray(), "text/csv", $"buyer-leads-{DateTime.UtcNow:yyyyMMdd}.csv");
            }

            using var wb = new XLWorkbook();
            var ws = wb.Worksheets.Add("Buyer Leads");
            var headers = new[] { "LeadCode", "FirstName", "LastName", "Mobile", "Email", "LookingFor", "PropertyType", "Locations", "BudgetMin", "BudgetMax", "BHK", "Source", "Status", "Advisor" };
            for (int c = 0; c < headers.Length; c++) ws.Cell(1, c + 1).Value = headers[c];

            for (int r = 0; r < leads.Count; r++)
            {
                var l = leads[r];
                int row = r + 2;
                ws.Cell(row, 1).Value = $"L{l.Id:D4}";
                ws.Cell(row, 2).Value = l.FirstName;
                ws.Cell(row, 3).Value = l.LastName;
                ws.Cell(row, 4).Value = l.Mobile;
                ws.Cell(row, 5).Value = l.Email;
                ws.Cell(row, 6).Value = l.LookingFor;
                ws.Cell(row, 7).Value = l.PreferredPropertyType;
                ws.Cell(row, 8).Value = l.PreferredLocations;
                ws.Cell(row, 9).Value = l.BudgetMin ?? 0;
                ws.Cell(row, 10).Value = l.BudgetMax ?? 0;
                ws.Cell(row, 11).Value = l.PreferredBhk;
                ws.Cell(row, 12).Value = l.LeadSource;
                ws.Cell(row, 13).Value = l.Status;
                ws.Cell(row, 14).Value = l.LeadOwner?.FullName ?? "";
            }
            ws.Columns().AdjustToContents();
            using var outStream = new MemoryStream();
            wb.SaveAs(outStream);
            return File(outStream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"buyer-leads-{DateTime.UtcNow:yyyyMMdd}.xlsx");
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.delete");
            if (err != null) return err;

            var entity = await _db.Leads.FirstOrDefaultAsync(l => l.Id == id && l.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("{id:int}/whatsapp/messages")]
        public async Task<IActionResult> GetWhatsAppMessages(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.view");
            if (err != null) return err;

            var scoped = await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(
                _db, _rbac, userId, _db.Leads.AsNoTracking().Where(l => l.IsActive && l.Id == id));
            var lead = await scoped.FirstOrDefaultAsync();
            if (lead == null) return NotFound();

            var messages = await _db.WhatsAppMessages
                .AsNoTracking()
                .Include(m => m.SentByUser)
                .Where(m => m.LeadId == id)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new
                {
                    m.Id,
                    m.LeadId,
                    m.WaMessageId,
                    m.Direction,
                    m.MessageType,
                    m.Body,
                    m.MediaUrl,
                    m.DeliveryStatus,
                    m.SentByUserId,
                    sentByUserName = m.SentByUser != null ? m.SentByUser.FullName : null,
                    m.CreatedAt
                })
                .ToListAsync();

            var nowUtc = DateTime.UtcNow;
            return Ok(new
            {
                leadId = lead.Id,
                waId = lead.WaId,
                waProfileName = lead.WaProfileName,
                freeReplyWindowExpiresAt = lead.FreeReplyWindowExpiresAt,
                isWindowActive = lead.FreeReplyWindowExpiresAt.HasValue && lead.FreeReplyWindowExpiresAt.Value > nowUtc,
                messages
            });
        }

        [HttpPost("{id:int}/whatsapp/send")]
        public async Task<IActionResult> SendWhatsAppMessage(int id, [FromQuery] int userId, [FromBody] WhatsAppSendMessageDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "leads.edit");
            if (err != null) return err;

            if (dto == null || string.IsNullOrWhiteSpace(dto.Body))
                return BadRequest("Message body is required.");

            var scoped = await RbacRecordScopeHelper.ApplyLeadOwnerScopeAsync(
                _db, _rbac, userId, _db.Leads.Where(l => l.IsActive && l.Id == id));
            var lead = await scoped.FirstOrDefaultAsync();
            if (lead == null) return NotFound();

            var saved = await _ingestion.SendOutboundWhatsAppAsync(lead, userId, dto);
            var senderName = await _db.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync();

            return Ok(new
            {
                saved.Id,
                saved.LeadId,
                saved.WaMessageId,
                saved.Direction,
                saved.MessageType,
                saved.Body,
                saved.MediaUrl,
                saved.DeliveryStatus,
                saved.SentByUserId,
                sentByUserName = senderName,
                saved.CreatedAt
            });
        }
    }
}
