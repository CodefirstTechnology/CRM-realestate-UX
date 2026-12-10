using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RealEstateCRM.Configuration;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers;

[ApiController]
[Route("api/webhooks/meta")]
public class MetaWebhookController : ControllerBase
{
    private readonly RealEstateDbContext _db;
    private readonly IWebhookLeadIngestionService _ingestion;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly WebhookOptions _webhookOptions;
    private readonly ILogger<MetaWebhookController> _logger;

    public MetaWebhookController(
        RealEstateDbContext db,
        IWebhookLeadIngestionService ingestion,
        IHttpClientFactory httpClientFactory,
        IOptions<WebhookOptions> webhookOptions,
        ILogger<MetaWebhookController> logger)
    {
        _db = db;
        _ingestion = ingestion;
        _httpClientFactory = httpClientFactory;
        _webhookOptions = webhookOptions.Value;
        _logger = logger;
    }

    [HttpGet("leads")]
    public async Task<IActionResult> Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge,
        CancellationToken ct)
    {
        var source = await _db.LeadSyncSources
            .AsNoTracking()
            .Include(x => x.Config)
            .FirstOrDefaultAsync(x => x.Code == "meta", ct);

        var expectedToken = !string.IsNullOrWhiteSpace(source?.Config?.VerifyToken)
            ? source.Config.VerifyToken
            : _webhookOptions.Meta.VerifyToken;

        if (string.Equals(mode, "subscribe", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(expectedToken) &&
            string.Equals(verifyToken, expectedToken, StringComparison.Ordinal))
        {
            return Content(challenge ?? string.Empty, "text/plain");
        }

        return Unauthorized("Meta webhook verification failed.");
    }

    [HttpPost("leads")]
    public async Task<IActionResult> ReceiveLead(CancellationToken ct)
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(ct);

        if (string.IsNullOrWhiteSpace(rawBody))
            return BadRequest("Empty webhook payload.");

        var source = await _db.LeadSyncSources
            .AsNoTracking()
            .Include(x => x.Config)
            .FirstOrDefaultAsync(x => x.Code == "meta", ct);

        if (source?.Config is { IsEnabled: false })
            return Ok(new { status = "ignored", reason = "Meta source is disabled." });

        var signature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(_webhookOptions.Meta.AppSecret) &&
            !_ingestion.VerifyMetaSignature(rawBody, signature, _webhookOptions.Meta.AppSecret))
        {
            _logger.LogWarning("Invalid X-Hub-Signature-256 on Meta webhook.");
            return Unauthorized("Invalid signature.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var results = new List<object>();

        // Case 1: Live Meta Lead Ads Graph webhook envelope { object: "page", entry: [...] }
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("entry", out var entryArr) &&
            entryArr.ValueKind == JsonValueKind.Array)
        {
            var accessToken = !string.IsNullOrWhiteSpace(source?.Config?.SecretOrApiKey)
                ? source.Config.SecretOrApiKey
                : null;

            foreach (var entry in entryArr.EnumerateArray())
            {
                if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var change in changes.EnumerateArray())
                {
                    var field = change.TryGetProperty("field", out var fProp) ? fProp.GetString() : null;
                    if (!string.Equals(field, "leadgen", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (!change.TryGetProperty("value", out var val) || val.ValueKind != JsonValueKind.Object)
                        continue;

                    var leadgenId = GetJsonString(val, "leadgen_id");
                    var formId = GetJsonString(val, "form_id");
                    var adId = GetJsonString(val, "ad_id");
                    var adsetId = GetJsonString(val, "adgroup_id") ?? GetJsonString(val, "adset_id");

                    WebhookLeadPayloadDto payload;
                    if (!string.IsNullOrWhiteSpace(leadgenId) && !string.IsNullOrWhiteSpace(accessToken))
                    {
                        payload = await FetchMetaLeadFromGraphAsync(leadgenId, accessToken, formId, adId, adsetId, ct)
                                  ?? BuildFallbackMetaDto(leadgenId, formId, adId, adsetId, val.GetRawText());
                    }
                    else
                    {
                        payload = BuildFallbackMetaDto(leadgenId, formId, adId, adsetId, val.GetRawText());
                    }

                    var (lead, isNew, isDup) = await _ingestion.IngestInboundLeadAsync(
                        "meta", "Meta Ads", payload, payload.Notes, ct);

                    results.Add(new
                    {
                        leadId = lead.Id,
                        firstName = lead.FirstName,
                        lastName = lead.LastName,
                        leadOwnerId = lead.LeadOwnerId,
                        isNewLead = isNew,
                        isDuplicateEvent = isDup
                    });
                }
            }

            return Ok(new { status = "ok", processed = results.Count, results });
        }

        // Case 2: Direct WebhookLeadPayloadDto JSON (simulator / Zapier / Make / custom integration)
        var directDto = JsonSerializer.Deserialize<WebhookLeadPayloadDto>(rawBody, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (directDto == null)
            return BadRequest("Invalid Meta lead payload.");

        directDto.Platform = string.IsNullOrWhiteSpace(directDto.Platform) ? "fb" : directDto.Platform;
        directDto.RawFormAnswersJson ??= rawBody;

        var (savedLead, isNewDirect, isDupDirect) = await _ingestion.IngestInboundLeadAsync(
            "meta", "Meta Ads", directDto, directDto.Notes, ct);

        return Ok(new
        {
            status = "ok",
            leadId = savedLead.Id,
            firstName = savedLead.FirstName,
            lastName = savedLead.LastName,
            leadOwnerId = savedLead.LeadOwnerId,
            isNewLead = isNewDirect,
            isDuplicateEvent = isDupDirect
        });
    }

    private async Task<WebhookLeadPayloadDto?> FetchMetaLeadFromGraphAsync(
        string leadgenId,
        string accessToken,
        string? formId,
        string? adId,
        string? adsetId,
        CancellationToken ct)
    {
        try
        {
            var client = _httpClientFactory.CreateClient();
            var url = $"https://graph.facebook.com/v21.0/{Uri.EscapeDataString(leadgenId)}" +
                      "?fields=id,created_time,field_data,ad_id,ad_name,adset_id,adset_name,campaign_id,campaign_name,form_id,platform";
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var resp = await client.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
            {
                _logger.LogWarning("Meta Graph API lead fetch failed ({Status}): {Body}", resp.StatusCode, body);
                return null;
            }

            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;

            var dto = new WebhookLeadPayloadDto
            {
                ExternalLeadId = GetJsonString(root, "id") ?? leadgenId,
                Platform = GetJsonString(root, "platform") ?? "fb",
                AdId = GetJsonString(root, "ad_id") ?? adId,
                AdName = GetJsonString(root, "ad_name"),
                AdsetId = GetJsonString(root, "adset_id") ?? adsetId,
                AdsetName = GetJsonString(root, "adset_name"),
                FormId = GetJsonString(root, "form_id") ?? formId,
                CampaignName = GetJsonString(root, "campaign_name"),
                RawFormAnswersJson = body
            };

            if (root.TryGetProperty("field_data", out var fields) && fields.ValueKind == JsonValueKind.Array)
            {
                var answerNotes = new List<string>();
                foreach (var item in fields.EnumerateArray())
                {
                    var key = (GetJsonString(item, "name") ?? string.Empty).Trim().ToLowerInvariant();
                    string? val = null;
                    if (item.TryGetProperty("values", out var valuesArr) && valuesArr.ValueKind == JsonValueKind.Array)
                    {
                        val = valuesArr.EnumerateArray().FirstOrDefault().GetString()?.Trim();
                    }

                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(val))
                        continue;

                    answerNotes.Add($"{key}: {val}");

                    switch (key)
                    {
                        case "full_name":
                        case "name":
                            dto.FullName = val;
                            break;
                        case "first_name":
                            dto.FirstName = val;
                            break;
                        case "last_name":
                            dto.LastName = val;
                            break;
                        case "email":
                            dto.Email = val;
                            break;
                        case "phone_number":
                        case "phone":
                        case "mobile":
                            dto.Mobile = val;
                            break;
                        case "city":
                        case "preferred_location":
                        case "preferred_locations":
                        case "location":
                            dto.PreferredLocations = val;
                            break;
                        case "property_type":
                        case "preferred_property_type":
                            dto.PreferredPropertyType = val;
                            break;
                        case "preferred_bhk":
                        case "bhk":
                        case "configuration":
                            dto.PreferredBhk = val;
                            break;
                        case "transaction_type":
                        case "looking_for":
                            dto.LookingFor = val;
                            break;
                        case "budget":
                        case "budget_range":
                            ParseBudgetIntoDto(val, dto);
                            break;
                        case "purchase_timeline":
                        case "when_are_you_planning_to_buy":
                        case "timeline":
                            dto.PurchaseTimeline = val;
                            break;
                        case "buyer_purpose":
                        case "purpose":
                            dto.BuyerPurpose = val;
                            break;
                        case "financing_type":
                        case "home_loan":
                        case "loan_required":
                            dto.FinancingType = val;
                            break;
                        case "preferred_visit_slot":
                        case "visit_slot":
                        case "preferred_visit_day":
                            dto.PreferredVisitSlot = val;
                            break;
                    }
                }

                if (answerNotes.Count > 0)
                    dto.Notes = string.Join(" | ", answerNotes);
            }

            return dto;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching Meta lead {LeadgenId} from Graph API.", leadgenId);
            return null;
        }
    }

    private static WebhookLeadPayloadDto BuildFallbackMetaDto(
        string? leadgenId, string? formId, string? adId, string? adsetId, string rawJson)
        => new()
        {
            ExternalLeadId = leadgenId,
            Platform = "fb",
            FormId = formId,
            AdId = adId,
            AdsetId = adsetId,
            FullName = $"Meta Lead {leadgenId ?? "Inbound"}",
            Notes = "Meta leadgen webhook received (configure Meta Page Access Token to auto-fetch full field_data).",
            RawFormAnswersJson = rawJson
        };

    private static void ParseBudgetIntoDto(string rawBudget, WebhookLeadPayloadDto dto)
    {
        var matches = Regex.Matches(rawBudget.Replace(",", ""), @"\d+(\.\d+)?");
        if (matches.Count == 0) return;

        decimal multiplier = 1m;
        var lower = rawBudget.ToLowerInvariant();
        if (lower.Contains("cr")) multiplier = 10_000_000m;
        else if (lower.Contains("lac") || lower.Contains("lakh") || lower.Contains("l")) multiplier = 100_000m;

        if (decimal.TryParse(matches[0].Value, out var first))
            dto.BudgetMin = first * multiplier;
        if (matches.Count > 1 && decimal.TryParse(matches[1].Value, out var second))
            dto.BudgetMax = second * multiplier;
        else if (dto.BudgetMin.HasValue)
            dto.BudgetMax = dto.BudgetMin;
    }

    private static string? GetJsonString(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}

[ApiController]
[Route("api/webhooks/whatsapp")]
public class WhatsAppWebhookController : ControllerBase
{
    private readonly RealEstateDbContext _db;
    private readonly IWebhookLeadIngestionService _ingestion;
    private readonly WebhookOptions _webhookOptions;
    private readonly ILogger<WhatsAppWebhookController> _logger;

    public WhatsAppWebhookController(
        RealEstateDbContext db,
        IWebhookLeadIngestionService ingestion,
        IOptions<WebhookOptions> webhookOptions,
        ILogger<WhatsAppWebhookController> logger)
    {
        _db = db;
        _ingestion = ingestion;
        _webhookOptions = webhookOptions.Value;
        _logger = logger;
    }

    [HttpGet("leads")]
    public async Task<IActionResult> Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge,
        CancellationToken ct)
    {
        var source = await _db.LeadSyncSources
            .AsNoTracking()
            .Include(x => x.Config)
            .FirstOrDefaultAsync(x => x.Code == "whatsapp", ct);

        var expectedToken = !string.IsNullOrWhiteSpace(source?.Config?.VerifyToken)
            ? source.Config.VerifyToken
            : _webhookOptions.WhatsApp.VerifyToken;

        if (string.Equals(mode, "subscribe", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(expectedToken) &&
            string.Equals(verifyToken, expectedToken, StringComparison.Ordinal))
        {
            return Content(challenge ?? string.Empty, "text/plain");
        }

        return Unauthorized("WhatsApp webhook verification failed.");
    }

    [HttpPost("leads")]
    public async Task<IActionResult> ReceiveMessage(CancellationToken ct)
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body);
        var rawBody = await reader.ReadToEndAsync(ct);

        if (string.IsNullOrWhiteSpace(rawBody))
            return BadRequest("Empty webhook payload.");

        var source = await _db.LeadSyncSources
            .AsNoTracking()
            .Include(x => x.Config)
            .FirstOrDefaultAsync(x => x.Code == "whatsapp", ct);

        if (source?.Config is { IsEnabled: false })
            return Ok(new { status = "ignored", reason = "WhatsApp source is disabled." });

        var signature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(_webhookOptions.Meta.AppSecret) &&
            !string.IsNullOrWhiteSpace(signature) &&
            !_ingestion.VerifyMetaSignature(rawBody, signature, _webhookOptions.Meta.AppSecret))
        {
            _logger.LogWarning("Invalid X-Hub-Signature-256 on WhatsApp webhook.");
            return Unauthorized("Invalid signature.");
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;

        // Case 1: Live WhatsApp Cloud API webhook envelope { object: "whatsapp_business_account", entry: [...] }
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("entry", out var entryArr) &&
            entryArr.ValueKind == JsonValueKind.Array)
        {
            var processedMessages = new List<object>();
            var updatedStatuses = 0;

            foreach (var entry in entryArr.EnumerateArray())
            {
                if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array)
                    continue;

                foreach (var change in changes.EnumerateArray())
                {
                    if (!change.TryGetProperty("value", out var val) || val.ValueKind != JsonValueKind.Object)
                        continue;

                    // Delivery/Read status callbacks
                    if (val.TryGetProperty("statuses", out var statusesArr) && statusesArr.ValueKind == JsonValueKind.Array)
                    {
                        var statusUpdates = new List<(string WaMessageId, string Status)>();
                        foreach (var st in statusesArr.EnumerateArray())
                        {
                            var stId = GetString(st, "id");
                            var stVal = GetString(st, "status");
                            if (!string.IsNullOrWhiteSpace(stId) && !string.IsNullOrWhiteSpace(stVal))
                                statusUpdates.Add((stId, stVal));
                        }

                        if (statusUpdates.Count > 0)
                            updatedStatuses += await _ingestion.UpdateWhatsAppMessageStatusesAsync(statusUpdates, ct);
                    }

                    // Build contact profile map by wa_id
                    var contactNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    if (val.TryGetProperty("contacts", out var contactsArr) && contactsArr.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var c in contactsArr.EnumerateArray())
                        {
                            var cWaId = GetString(c, "wa_id");
                            if (!string.IsNullOrWhiteSpace(cWaId) &&
                                c.TryGetProperty("profile", out var profile) &&
                                profile.ValueKind == JsonValueKind.Object)
                            {
                                var pName = GetString(profile, "name");
                                if (!string.IsNullOrWhiteSpace(pName))
                                    contactNames[cWaId] = pName;
                            }
                        }
                    }

                    if (!val.TryGetProperty("messages", out var msgsArr) || msgsArr.ValueKind != JsonValueKind.Array)
                        continue;

                    foreach (var msg in msgsArr.EnumerateArray())
                    {
                        var waMessageId = GetString(msg, "id");
                        var fromWaId = GetString(msg, "from");
                        var msgType = GetString(msg, "type") ?? "text";
                        var profileName = !string.IsNullOrWhiteSpace(fromWaId) && contactNames.TryGetValue(fromWaId, out var pn)
                            ? pn
                            : null;

                        var bodyText = ExtractWhatsAppMessageText(msg, msgType);

                        string? referralUrl = null;
                        string? referralHeadline = null;
                        string? ctwaSourceId = null;
                        if (msg.TryGetProperty("referral", out var refObj) && refObj.ValueKind == JsonValueKind.Object)
                        {
                            referralUrl = GetString(refObj, "source_url");
                            referralHeadline = GetString(refObj, "headline") ?? GetString(refObj, "body");
                            ctwaSourceId = GetString(refObj, "source_id");
                        }

                        var dto = new WebhookLeadPayloadDto
                        {
                            WaMessageId = waMessageId,
                            WaId = fromWaId,
                            WaProfileName = profileName,
                            FullName = profileName,
                            Mobile = fromWaId,
                            Platform = "whatsapp",
                            MessageType = msgType,
                            Notes = bodyText,
                            ReferralSourceUrl = referralUrl,
                            ReferralHeadline = referralHeadline,
                            AdId = ctwaSourceId,
                            RawFormAnswersJson = msg.GetRawText()
                        };

                        var (lead, isNew, isDup) = await _ingestion.IngestInboundLeadAsync(
                            "whatsapp", "WhatsApp", dto, bodyText, ct);

                        processedMessages.Add(new
                        {
                            leadId = lead.Id,
                            firstName = lead.FirstName,
                            lastName = lead.LastName,
                            leadOwnerId = lead.LeadOwnerId,
                            isNewLead = isNew,
                            isDuplicateEvent = isDup
                        });
                    }
                }
            }

            return Ok(new
            {
                status = "ok",
                processedMessages = processedMessages.Count,
                updatedStatuses,
                results = processedMessages
            });
        }

        // Case 2: Direct WebhookLeadPayloadDto JSON (simulator / BSP webhook)
        var directDto = JsonSerializer.Deserialize<WebhookLeadPayloadDto>(rawBody, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (directDto == null)
            return BadRequest("Invalid WhatsApp webhook payload.");

        directDto.Platform = "whatsapp";
        directDto.WaId ??= directDto.Mobile;
        directDto.RawFormAnswersJson ??= rawBody;

        var msgBody = !string.IsNullOrWhiteSpace(directDto.Notes)
            ? directDto.Notes
            : GetString(root, "message");
        var (savedLead, isNewDirect, isDupDirect) = await _ingestion.IngestInboundLeadAsync(
            "whatsapp", "WhatsApp", directDto, msgBody, ct);

        return Ok(new
        {
            status = "ok",
            leadId = savedLead.Id,
            firstName = savedLead.FirstName,
            lastName = savedLead.LastName,
            leadOwnerId = savedLead.LeadOwnerId,
            isNewLead = isNewDirect,
            isDuplicateEvent = isDupDirect
        });
    }

    private static string ExtractWhatsAppMessageText(JsonElement msg, string msgType)
    {
        if (msgType == "text" && msg.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.Object)
            return GetString(t, "body") ?? string.Empty;

        if (msgType == "button" && msg.TryGetProperty("button", out var b) && b.ValueKind == JsonValueKind.Object)
            return GetString(b, "text") ?? GetString(b, "payload") ?? "[Button Reply]";

        if (msgType == "interactive" && msg.TryGetProperty("interactive", out var iObj) && iObj.ValueKind == JsonValueKind.Object)
        {
            if (iObj.TryGetProperty("button_reply", out var br) && br.ValueKind == JsonValueKind.Object)
                return GetString(br, "title") ?? "[Interactive Button]";
            if (iObj.TryGetProperty("list_reply", out var lr) && lr.ValueKind == JsonValueKind.Object)
                return GetString(lr, "title") ?? "[List Selection]";
        }

        if (msg.TryGetProperty(msgType, out var mediaObj) && mediaObj.ValueKind == JsonValueKind.Object)
        {
            var caption = GetString(mediaObj, "caption");
            if (!string.IsNullOrWhiteSpace(caption))
                return $"[{msgType.ToUpperInvariant()}] {caption}";
        }

        if (msgType == "location" && msg.TryGetProperty("location", out var loc) && loc.ValueKind == JsonValueKind.Object)
        {
            var name = GetString(loc, "name") ?? GetString(loc, "address") ?? "Shared Location";
            return $"[Location] {name}";
        }

        return $"[{msgType} message]";
    }

    private static string? GetString(JsonElement el, string prop)
        => el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
}

[ApiController]
[Route("api/lead-sync")]
public class LeadWebhookConfigController : ControllerBase
{
    private readonly RealEstateDbContext _db;
    private readonly IRbacService _rbac;

    public LeadWebhookConfigController(RealEstateDbContext db, IRbacService rbac)
    {
        _db = db;
        _rbac = rbac;
    }

    [HttpGet("sources")]
    public async Task<IActionResult> GetSources([FromQuery] int userId, CancellationToken ct)
    {
        var guard = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "settings.view");
        if (guard != null) return guard;

        var sources = await _db.LeadSyncSources
            .AsNoTracking()
            .Include(s => s.Config)
            .OrderBy(s => s.Id)
            .ToListAsync(ct);

        var sourceIds = sources.Select(s => s.Id).ToList();
        var assignments = await _db.LeadSyncSourceAssignments
            .AsNoTracking()
            .Where(a => sourceIds.Contains(a.SourceId))
            .OrderBy(a => a.SortOrder)
            .ToListAsync(ct);

        var recentLogs = await _db.LeadSyncLogs
            .AsNoTracking()
            .Where(l => sourceIds.Contains(l.SourceId))
            .OrderByDescending(l => l.ReceivedAt)
            .Take(25)
            .ToListAsync(ct);

        var mappedSources = sources.Select(s => new
        {
            s.Id,
            s.Code,
            s.Name,
            isEnabled = s.Config?.IsEnabled ?? false,
            webhookUrl = s.Config?.WebhookUrl ?? $"/api/webhooks/{s.Code}/leads",
            verifyToken = s.Config?.VerifyToken ?? string.Empty,
            phoneNumberId = s.Config?.PhoneNumberId ?? string.Empty,
            hasSecret = !string.IsNullOrEmpty(s.Config?.SecretOrApiKey),
            defaultCampaignName = s.Config?.DefaultCampaignName ?? string.Empty,
            assignedUserIds = assignments
                .Where(a => a.SourceId == s.Id)
                .Select(a => a.UserId)
                .ToList(),
        });

        var mappedLogs = recentLogs.Select(l => new
        {
            l.Id,
            l.SourceId,
            l.Status,
            l.PayloadSummary,
            l.ReceivedAt,
            l.LeadId,
            l.AssignedUserId,
        });

        return Ok(new { sources = mappedSources, recentLogs = mappedLogs });
    }

    public class UpdateWebhookSourceDto
    {
        public bool IsEnabled { get; set; }
        public string? VerifyToken { get; set; }
        public string? SecretOrApiKey { get; set; }
        public string? PhoneNumberId { get; set; }
        public string? DefaultCampaignName { get; set; }
        public List<int>? AssignedUserIds { get; set; }
    }

    [HttpPut("sources/{id:int}")]
    public async Task<IActionResult> UpdateSource(
        int id,
        [FromQuery] int userId,
        [FromBody] UpdateWebhookSourceDto dto,
        CancellationToken ct)
    {
        var guard = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "settings.manage");
        if (guard != null) return guard;

        var source = await _db.LeadSyncSources
            .Include(s => s.Config)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
        if (source == null) return NotFound();

        if (source.Config == null)
        {
            source.Config = new LeadSyncSourceConfig
            {
                SourceId = source.Id,
                WebhookUrl = $"/api/webhooks/{source.Code}/leads"
            };
        }

        source.Config.IsEnabled = dto.IsEnabled;
        source.Config.VerifyToken = dto.VerifyToken?.Trim() ?? string.Empty;
        source.Config.PhoneNumberId = dto.PhoneNumberId?.Trim() ?? string.Empty;
        source.Config.DefaultCampaignName = dto.DefaultCampaignName?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(dto.SecretOrApiKey))
            source.Config.SecretOrApiKey = dto.SecretOrApiKey.Trim();

        List<int> updatedAssignedIds;
        if (dto.AssignedUserIds != null)
        {
            updatedAssignedIds = dto.AssignedUserIds.Distinct().ToList();
            var existingAssignments = await _db.LeadSyncSourceAssignments
                .Where(a => a.SourceId == source.Id)
                .ToListAsync(ct);
            _db.LeadSyncSourceAssignments.RemoveRange(existingAssignments);

            for (var i = 0; i < updatedAssignedIds.Count; i++)
            {
                await _db.LeadSyncSourceAssignments.AddAsync(new LeadSyncSourceAssignment
                {
                    SourceId = source.Id,
                    UserId = updatedAssignedIds[i],
                    SortOrder = i + 1
                }, ct);
            }
        }
        else
        {
            updatedAssignedIds = await _db.LeadSyncSourceAssignments
                .AsNoTracking()
                .Where(a => a.SourceId == source.Id)
                .OrderBy(a => a.SortOrder)
                .Select(a => a.UserId)
                .ToListAsync(ct);
        }

        source.Config.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return Ok(new
        {
            source.Id,
            source.Code,
            source.Name,
            isEnabled = source.Config.IsEnabled,
            webhookUrl = source.Config.WebhookUrl,
            verifyToken = source.Config.VerifyToken,
            phoneNumberId = source.Config.PhoneNumberId,
            hasSecret = !string.IsNullOrEmpty(source.Config.SecretOrApiKey),
            defaultCampaignName = source.Config.DefaultCampaignName,
            assignedUserIds = updatedAssignedIds
        });
    }
}
