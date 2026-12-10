using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Hubs;
using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public interface IWebhookLeadIngestionService
    {
        Task<(Lead Lead, bool IsNewLead, bool IsDuplicate)> IngestInboundLeadAsync(
            string sourceCode,
            string leadSourceLabel,
            WebhookLeadPayloadDto payload,
            string? inboundMessageBody = null,
            CancellationToken ct = default);

        Task<int> UpdateWhatsAppMessageStatusesAsync(
            IEnumerable<(string WaMessageId, string Status)> updates,
            CancellationToken ct = default);

        Task<WhatsAppMessage> SendOutboundWhatsAppAsync(
            Lead lead,
            int userId,
            WhatsAppSendMessageDto dto,
            CancellationToken ct = default);

        bool VerifyMetaSignature(string rawBody, string? signatureHeader, string? appSecret);
    }

    public class WebhookLeadIngestionService : IWebhookLeadIngestionService
    {
        private readonly RealEstateDbContext _db;
        private readonly ILeadSyncRoundRobinService _roundRobin;
        private readonly IHubContext<UserStatusHub> _hub;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<WebhookLeadIngestionService> _logger;

        public WebhookLeadIngestionService(
            RealEstateDbContext db,
            ILeadSyncRoundRobinService roundRobin,
            IHubContext<UserStatusHub> hub,
            IHttpClientFactory httpClientFactory,
            ILogger<WebhookLeadIngestionService> logger)
        {
            _db = db;
            _roundRobin = roundRobin;
            _hub = hub;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        public bool VerifyMetaSignature(string rawBody, string? signatureHeader, string? appSecret)
        {
            if (string.IsNullOrWhiteSpace(appSecret)) return true;
            if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
                return false;

            var expectedHex = signatureHeader["sha256=".Length..].Trim().ToLowerInvariant();
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(appSecret.Trim()));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(rawBody));
            var computedHex = Convert.ToHexString(hash).ToLowerInvariant();
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(computedHex),
                Encoding.UTF8.GetBytes(expectedHex));
        }

        public async Task<(Lead Lead, bool IsNewLead, bool IsDuplicate)> IngestInboundLeadAsync(
            string sourceCode,
            string leadSourceLabel,
            WebhookLeadPayloadDto payload,
            string? inboundMessageBody = null,
            CancellationToken ct = default)
        {
            var source = await _db.LeadSyncSources.Include(s => s.Config)
                .FirstOrDefaultAsync(s => s.Code == sourceCode, ct);

            var extId = (payload.ExternalLeadId ?? string.Empty).Trim();
            var waMsgId = (payload.WaMessageId ?? string.Empty).Trim();

            // 1. Idempotency checks for Meta leadgen retries and WhatsApp message retries
            if (!string.IsNullOrEmpty(waMsgId))
            {
                var existingMsg = await _db.WhatsAppMessages.AsNoTracking()
                    .Include(m => m.Lead)
                    .FirstOrDefaultAsync(m => m.WaMessageId == waMsgId, ct);
                if (existingMsg != null)
                {
                    return (existingMsg.Lead, false, true);
                }
            }

            if (!string.IsNullOrEmpty(extId))
            {
                var existingByExt = await _db.Leads
                    .FirstOrDefaultAsync(l => l.IsActive && l.ExternalLeadId == extId, ct);
                if (existingByExt != null)
                {
                    return (existingByExt, false, true);
                }
            }

            var rawPhone = (payload.Mobile ?? payload.Phone ?? payload.WaId ?? string.Empty).Trim();
            var normalizedDigits = DigitsOnly(rawPhone);
            var waIdDigits = DigitsOnly(payload.WaId ?? rawPhone);
            var last10 = Last10Digits(normalizedDigits);
            var cleanEmail = (payload.Email ?? string.Empty).Trim().ToLowerInvariant();
            var nowUtc = DateTime.UtcNow;

            // 2. Find-or-create open lead by normalized phone / wa_id / email
            Lead? lead = await FindOpenLeadAsync(waIdDigits, last10, cleanEmail, ct);
            bool isNewLead = lead == null;

            bool hasCtwaReferral = !string.IsNullOrWhiteSpace(payload.ReferralSourceUrl) || !string.IsNullOrWhiteSpace(payload.ReferralHeadline);
            DateTime? whatsappExpiry = string.Equals(sourceCode, "whatsapp", StringComparison.OrdinalIgnoreCase)
                ? nowUtc.AddHours(hasCtwaReferral ? 72 : 24)
                : null;

            if (isNewLead)
            {
                var ownerId = await _roundRobin.ResolveAndAdvanceNextOwnerAsync(sourceCode, ct);
                var (firstName, lastName) = SplitName(payload.FirstName, payload.LastName, payload.FullName ?? payload.WaProfileName, leadSourceLabel);
                var matchedPropId = payload.MatchedPropertyId ?? await TryAutoMatchPropertyIdAsync(payload, ct);

                lead = new Lead
                {
                    FirstName = firstName,
                    LastName = lastName,
                    Mobile = NormalizeDisplayPhone(rawPhone, normalizedDigits),
                    Email = payload.Email?.Trim() ?? string.Empty,
                    LookingFor = string.IsNullOrWhiteSpace(payload.LookingFor) ? "Buy" : payload.LookingFor.Trim(),
                    PreferredPropertyType = payload.PreferredPropertyType?.Trim() ?? string.Empty,
                    PreferredLocations = payload.PreferredLocations?.Trim() ?? string.Empty,
                    BudgetMin = payload.BudgetMin,
                    BudgetMax = payload.BudgetMax,
                    PreferredBhk = payload.PreferredBhk?.Trim() ?? string.Empty,
                    LeadSource = leadSourceLabel,
                    CampaignName = !string.IsNullOrWhiteSpace(payload.CampaignName)
                        ? payload.CampaignName.Trim()
                        : (source?.Config?.DefaultCampaignName ?? $"{leadSourceLabel} Inbound"),
                    Status = "New",
                    LeadOwnerId = ownerId,
                    ExternalLeadId = extId,
                    Platform = !string.IsNullOrWhiteSpace(payload.Platform)
                        ? payload.Platform.Trim().ToLowerInvariant()
                        : (sourceCode == "whatsapp" ? "whatsapp" : "fb"),
                    AdId = payload.AdId?.Trim() ?? string.Empty,
                    AdName = payload.AdName?.Trim() ?? string.Empty,
                    AdsetId = payload.AdsetId?.Trim() ?? string.Empty,
                    AdsetName = payload.AdsetName?.Trim() ?? string.Empty,
                    FormId = payload.FormId?.Trim() ?? string.Empty,
                    FormName = payload.FormName?.Trim() ?? string.Empty,
                    MatchedPropertyId = matchedPropId,
                    RawFormAnswersJson = NormalizeJsonb(payload.RawFormAnswersJson),
                    PurchaseTimeline = payload.PurchaseTimeline?.Trim() ?? string.Empty,
                    BuyerPurpose = payload.BuyerPurpose?.Trim() ?? string.Empty,
                    FinancingType = payload.FinancingType?.Trim() ?? string.Empty,
                    PreferredVisitSlot = payload.PreferredVisitSlot?.Trim() ?? string.Empty,
                    WaId = waIdDigits,
                    WaProfileName = payload.WaProfileName?.Trim() ?? string.Empty,
                    ReferralSourceUrl = payload.ReferralSourceUrl?.Trim() ?? string.Empty,
                    ReferralHeadline = payload.ReferralHeadline?.Trim() ?? string.Empty,
                    FreeReplyWindowExpiresAt = whatsappExpiry,
                    Notes = $"{source?.MarkerName ?? $"[{sourceCode.ToUpperInvariant()}_SYNC]"} {payload.Notes}".Trim(),
                    IsActive = true,
                };

                await _db.Leads.AddAsync(lead, ct);
                await _db.SaveChangesAsync(ct);
            }
            else
            {
                // Existing open lead: keep existing LeadOwnerId, enrich blank metadata, refresh WA reply window
                if (whatsappExpiry.HasValue)
                {
                    lead!.FreeReplyWindowExpiresAt = whatsappExpiry;
                }
                if (string.IsNullOrWhiteSpace(lead!.WaId) && !string.IsNullOrWhiteSpace(waIdDigits))
                    lead.WaId = waIdDigits;
                if (string.IsNullOrWhiteSpace(lead.WaProfileName) && !string.IsNullOrWhiteSpace(payload.WaProfileName))
                    lead.WaProfileName = payload.WaProfileName.Trim();
                if (string.IsNullOrWhiteSpace(lead.ReferralSourceUrl) && !string.IsNullOrWhiteSpace(payload.ReferralSourceUrl))
                    lead.ReferralSourceUrl = payload.ReferralSourceUrl.Trim();
                if (string.IsNullOrWhiteSpace(lead.ReferralHeadline) && !string.IsNullOrWhiteSpace(payload.ReferralHeadline))
                    lead.ReferralHeadline = payload.ReferralHeadline.Trim();
                if (string.IsNullOrWhiteSpace(lead.PurchaseTimeline) && !string.IsNullOrWhiteSpace(payload.PurchaseTimeline))
                    lead.PurchaseTimeline = payload.PurchaseTimeline.Trim();
                if (string.IsNullOrWhiteSpace(lead.BuyerPurpose) && !string.IsNullOrWhiteSpace(payload.BuyerPurpose))
                    lead.BuyerPurpose = payload.BuyerPurpose.Trim();
                if (string.IsNullOrWhiteSpace(lead.FinancingType) && !string.IsNullOrWhiteSpace(payload.FinancingType))
                    lead.FinancingType = payload.FinancingType.Trim();
                if (string.IsNullOrWhiteSpace(lead.PreferredVisitSlot) && !string.IsNullOrWhiteSpace(payload.PreferredVisitSlot))
                    lead.PreferredVisitSlot = payload.PreferredVisitSlot.Trim();
                if (!lead.MatchedPropertyId.HasValue)
                    lead.MatchedPropertyId = payload.MatchedPropertyId ?? await TryAutoMatchPropertyIdAsync(payload, ct);

                var tag = sourceCode == "whatsapp" ? "[WHATSAPP_MSG]" : "[META_REENQUIRY]";
                var summaryMsg = sourceCode == "whatsapp"
                    ? $"{tag} Inbound WhatsApp message: {Truncate(inboundMessageBody ?? payload.Notes ?? "Message received", 240)}"
                    : $"{tag} Buyer re-enquired via {payload.CampaignName ?? payload.AdName ?? "Meta Lead Ad"}";

                _db.LeadActivities.Add(new LeadActivity
                {
                    LeadId = lead.Id,
                    ActivityType = sourceCode == "whatsapp" ? "whatsapp_inbound" : "meta_reenquiry",
                    Message = summaryMsg,
                    ActorName = lead.WaProfileName is { Length: > 0 } wp ? wp : $"{lead.FirstName} {lead.LastName}".Trim(),
                    CreatedAt = nowUtc,
                });
                _db.ActivityLogs.Add(new ActivityLog
                {
                    EntityType = "lead",
                    EntityId = lead.Id,
                    ActionType = sourceCode == "whatsapp" ? "whatsapp_inbound" : "meta_reenquiry",
                    ActorName = lead.WaProfileName is { Length: > 0 } wp2 ? wp2 : $"{lead.FirstName} {lead.LastName}".Trim(),
                    Message = summaryMsg,
                    CreatedAt = nowUtc,
                });

                await _db.SaveChangesAsync(ct);
            }

            // 3. Record WhatsApp message row when source is WhatsApp
            if (string.Equals(sourceCode, "whatsapp", StringComparison.OrdinalIgnoreCase))
            {
                var msgBody = !string.IsNullOrWhiteSpace(inboundMessageBody)
                    ? inboundMessageBody.Trim()
                    : (!string.IsNullOrWhiteSpace(payload.Notes) ? payload.Notes.Trim() : $"Inbound WhatsApp inquiry ({payload.PreferredLocations ?? "Property"})");

                var waMsg = new WhatsAppMessage
                {
                    LeadId = lead.Id,
                    WaMessageId = string.IsNullOrEmpty(waMsgId) ? $"sim-in-{Guid.NewGuid():N}" : waMsgId,
                    Direction = "Inbound",
                    MessageType = string.IsNullOrWhiteSpace(payload.MessageType) ? "text" : payload.MessageType.Trim().ToLowerInvariant(),
                    Body = msgBody,
                    MediaUrl = payload.MediaUrl?.Trim() ?? string.Empty,
                    DeliveryStatus = "Received",
                    CreatedAt = nowUtc,
                };
                await _db.WhatsAppMessages.AddAsync(waMsg, ct);
                await _db.SaveChangesAsync(ct);
            }

            // 4. Write LeadSyncLog
            if (source != null)
            {
                await _db.LeadSyncLogs.AddAsync(new LeadSyncLog
                {
                    SourceId = source.Id,
                    ReceivedAt = nowUtc,
                    Status = isNewLead ? "Success" : "Deduplicated",
                    LeadId = lead.Id,
                    AssignedUserId = lead.LeadOwnerId,
                    PayloadSummary = JsonSerializer.Serialize(new
                    {
                        lead.Id,
                        isNewLead,
                        lead.FirstName,
                        lead.Mobile,
                        lead.CampaignName,
                        lead.Platform,
                    }),
                }, ct);
                await _db.SaveChangesAsync(ct);
            }

            // 5. Notify assigned advisor (+ Admins) via SignalR on re-enquiry or WhatsApp message
            if (!isNewLead || string.Equals(sourceCode, "whatsapp", StringComparison.OrdinalIgnoreCase))
            {
                await BroadcastNotificationAsync(lead, sourceCode, isNewLead, inboundMessageBody ?? payload.Notes ?? string.Empty, ct);
            }

            return (lead, isNewLead, false);
        }

        public async Task<int> UpdateWhatsAppMessageStatusesAsync(
            IEnumerable<(string WaMessageId, string Status)> updates,
            CancellationToken ct = default)
        {
            var list = updates.Where(u => !string.IsNullOrWhiteSpace(u.WaMessageId)).ToList();
            if (list.Count == 0) return 0;

            var ids = list.Select(u => u.WaMessageId.Trim()).Distinct().ToList();
            var msgs = await _db.WhatsAppMessages.Where(m => m.WaMessageId != null && ids.Contains(m.WaMessageId)).ToListAsync(ct);
            if (msgs.Count == 0) return 0;

            foreach (var msg in msgs)
            {
                var match = list.LastOrDefault(u => u.WaMessageId.Trim() == msg.WaMessageId);
                if (!string.IsNullOrWhiteSpace(match.Status))
                {
                    msg.DeliveryStatus = NormalizeDeliveryStatus(match.Status);
                }
            }
            await _db.SaveChangesAsync(ct);
            return msgs.Count;
        }

        public async Task<WhatsAppMessage> SendOutboundWhatsAppAsync(
            Lead lead,
            int userId,
            WhatsAppSendMessageDto dto,
            CancellationToken ct = default)
        {
            var nowUtc = DateTime.UtcNow;
            var actorName = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "Advisor";
            var waConfig = await _db.LeadSyncSources.AsNoTracking()
                .Include(s => s.Config)
                .Where(s => s.Code == "whatsapp")
                .Select(s => s.Config)
                .FirstOrDefaultAsync(ct);

            string deliveryStatus = "Sent";
            string waMessageId = $"sim-out-{Guid.NewGuid():N}";
            string recipient = !string.IsNullOrWhiteSpace(lead.WaId) ? lead.WaId : DigitsOnly(lead.Mobile);

            if (waConfig != null && !string.IsNullOrWhiteSpace(waConfig.SecretOrApiKey) && !string.IsNullOrWhiteSpace(waConfig.PhoneNumberId) && !string.IsNullOrWhiteSpace(recipient))
            {
                try
                {
                    var client = _httpClientFactory.CreateClient();
                    var url = $"https://graph.facebook.com/v21.0/{waConfig.PhoneNumberId.Trim()}/messages";
                    using var req = new HttpRequestMessage(HttpMethod.Post, url);
                    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", waConfig.SecretOrApiKey.Trim());
                    var graphPayload = new
                    {
                        messaging_product = "whatsapp",
                        to = recipient,
                        type = "text",
                        text = new { body = dto.Body.Trim() }
                    };
                    req.Content = new StringContent(JsonSerializer.Serialize(graphPayload), Encoding.UTF8, "application/json");
                    using var resp = await client.SendAsync(req, ct);
                    var respBody = await resp.Content.ReadAsStringAsync(ct);
                    if (resp.IsSuccessStatusCode)
                    {
                        using var doc = JsonDocument.Parse(respBody);
                        if (doc.RootElement.TryGetProperty("messages", out var msgsArr) && msgsArr.GetArrayLength() > 0)
                        {
                            waMessageId = msgsArr[0].GetProperty("id").GetString() ?? waMessageId;
                        }
                        deliveryStatus = "Sent";
                    }
                    else
                    {
                        _logger.LogWarning("[WhatsApp Send] Graph API returned {Status}: {Body}", resp.StatusCode, respBody);
                        deliveryStatus = "Failed";
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[WhatsApp Send] Graph API request failed.");
                    deliveryStatus = "Failed";
                }
            }

            var message = new WhatsAppMessage
            {
                LeadId = lead.Id,
                WaMessageId = waMessageId,
                Direction = "Outbound",
                MessageType = string.IsNullOrWhiteSpace(dto.MessageType) ? "text" : dto.MessageType.Trim().ToLowerInvariant(),
                Body = dto.Body.Trim(),
                MediaUrl = dto.MediaUrl?.Trim() ?? string.Empty,
                DeliveryStatus = deliveryStatus,
                SentByUserId = userId,
                CreatedAt = nowUtc,
            };

            await _db.WhatsAppMessages.AddAsync(message, ct);
            _db.LeadActivities.Add(new LeadActivity
            {
                LeadId = lead.Id,
                ActivityType = "whatsapp_outbound",
                Message = $"[WHATSAPP_OUT] {actorName}: {Truncate(dto.Body.Trim(), 240)}",
                ActorUserId = userId,
                ActorName = actorName,
                CreatedAt = nowUtc,
            });
            _db.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "lead",
                EntityId = lead.Id,
                ActionType = "whatsapp_outbound",
                ActorUserId = userId,
                ActorName = actorName,
                Message = $"{actorName} sent WhatsApp reply: {Truncate(dto.Body.Trim(), 200)}",
                CreatedAt = nowUtc,
            });
            await _db.SaveChangesAsync(ct);
            return message;
        }

        private async Task<Lead?> FindOpenLeadAsync(string waIdDigits, string last10, string cleanEmail, CancellationToken ct)
        {
            var openLeads = _db.Leads.Where(l => l.IsActive && l.Status != "Lost" && l.Status != "Converted");

            if (!string.IsNullOrEmpty(waIdDigits))
            {
                var byWa = await openLeads.FirstOrDefaultAsync(l => l.WaId == waIdDigits, ct);
                if (byWa != null) return byWa;
            }

            if (!string.IsNullOrEmpty(last10))
            {
                var candidates = await openLeads
                    .Where(l => l.Mobile != "" || l.WaId != "")
                    .OrderByDescending(l => l.Id)
                    .ToListAsync(ct);

                var phoneMatch = candidates.FirstOrDefault(l =>
                    Last10Digits(DigitsOnly(l.Mobile)) == last10 ||
                    Last10Digits(DigitsOnly(l.WaId)) == last10);
                if (phoneMatch != null) return phoneMatch;
            }

            if (!string.IsNullOrEmpty(cleanEmail))
            {
                return await openLeads.FirstOrDefaultAsync(l => l.Email.ToLower() == cleanEmail, ct);
            }

            return null;
        }

        private async Task<int?> TryAutoMatchPropertyIdAsync(WebhookLeadPayloadDto payload, CancellationToken ct)
        {
            var haystack = $"{payload.CampaignName} {payload.AdName} {payload.FormName} {payload.ReferralHeadline} {payload.Notes}".Trim();
            if (string.IsNullOrWhiteSpace(haystack)) return null;

            var codeMatch = Regex.Match(haystack, @"PRP-\d{4}-\d{4}", RegexOptions.IgnoreCase);
            if (codeMatch.Success)
            {
                var code = codeMatch.Value.ToUpperInvariant();
                var byCode = await _db.Properties.AsNoTracking()
                    .Where(p => p.IsActive && p.PropertyCode.ToUpper() == code)
                    .Select(p => (int?)p.Id)
                    .FirstOrDefaultAsync(ct);
                if (byCode.HasValue) return byCode;
            }

            var activeProps = await _db.Properties.AsNoTracking()
                .Where(p => p.IsActive)
                .Select(p => new { p.Id, p.ProjectName, p.Title })
                .ToListAsync(ct);

            foreach (var p in activeProps)
            {
                if (!string.IsNullOrWhiteSpace(p.ProjectName) && haystack.Contains(p.ProjectName, StringComparison.OrdinalIgnoreCase))
                    return p.Id;
            }

            return null;
        }

        private async Task BroadcastNotificationAsync(Lead lead, string sourceCode, bool isNewLead, string messageText, CancellationToken ct)
        {
            try
            {
                var payload = new
                {
                    leadId = lead.Id,
                    leadCode = $"L{lead.Id:D4}",
                    buyerName = $"{lead.FirstName} {lead.LastName}".Trim(),
                    source = sourceCode,
                    isNewLead,
                    message = Truncate(messageText, 160),
                    receivedAt = DateTime.UtcNow,
                };

                var eventName = string.Equals(sourceCode, "whatsapp", StringComparison.OrdinalIgnoreCase)
                    ? "WhatsAppMessageReceived"
                    : "LeadReEnquiry";

                if (lead.LeadOwnerId is int ownerId && ownerId > 0)
                {
                    await _hub.Clients.Group($"User_{ownerId}").SendAsync(eventName, payload, ct);
                }
                await _hub.Clients.Group(UserStatusHub.AdminsGroupName).SendAsync(eventName, payload, ct);
            }
            catch { }
        }

        private static string DigitsOnly(string? input) =>
            string.IsNullOrWhiteSpace(input) ? string.Empty : new string(input.Where(char.IsDigit).ToArray());

        private static string Last10Digits(string digits) =>
            digits.Length >= 10 ? digits[^10..] : digits;

        private static string NormalizeDisplayPhone(string raw, string digits)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            if (raw.StartsWith("+")) return raw.Trim();
            if (digits.Length == 10) return $"+91{digits}";
            return digits.Length > 0 ? $"+{digits}" : raw.Trim();
        }

        private static (string First, string Last) SplitName(string? first, string? last, string? full, string fallback)
        {
            if (!string.IsNullOrWhiteSpace(first)) return (first.Trim(), last?.Trim() ?? string.Empty);
            var parts = (full ?? $"{fallback} Lead").Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return (parts.ElementAtOrDefault(0) ?? fallback, parts.ElementAtOrDefault(1) ?? string.Empty);
        }

        private static string NormalizeJsonb(string? json)
        {
            if (string.IsNullOrWhiteSpace(json)) return "{}";
            try
            {
                using var _ = JsonDocument.Parse(json);
                return json;
            }
            catch
            {
                return JsonSerializer.Serialize(new { raw = json });
            }
        }

        private static string NormalizeDeliveryStatus(string status) => status.Trim().ToLowerInvariant() switch
        {
            "sent" => "Sent",
            "delivered" => "Delivered",
            "read" => "Read",
            "failed" => "Failed",
            _ => "Sent",
        };

        private static string Truncate(string s, int max) =>
            string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..max] + "…";
    }
}
