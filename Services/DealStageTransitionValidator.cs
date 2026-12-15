using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public interface IDealStageTransitionValidator
    {
        string? NormalizeStage(string? stage);
        DealStageValidationResult Validate(
            Deal deal,
            string? targetStageRaw,
            string? lostReason,
            string? comment,
            bool canReopen);
    }

    public sealed class DealStageValidationResult
    {
        public bool IsValid { get; init; }
        public int StatusCode { get; init; } = StatusCodes.Status200OK;
        public string Code { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
        public string NormalizedStage { get; init; } = string.Empty;
        public IReadOnlyList<string> MissingRequirements { get; init; } = Array.Empty<string>();

        public static DealStageValidationResult Success(string normalizedStage) => new()
        {
            IsValid = true,
            StatusCode = StatusCodes.Status200OK,
            NormalizedStage = normalizedStage,
        };

        public static DealStageValidationResult Fail(
            int statusCode,
            string code,
            string message,
            string targetStage = "",
            IReadOnlyList<string>? missingRequirements = null) => new()
        {
            IsValid = false,
            StatusCode = statusCode,
            Code = code,
            Message = message,
            NormalizedStage = targetStage,
            MissingRequirements = missingRequirements ?? Array.Empty<string>(),
        };
    }

    /// <summary>
    /// Enforces canonical pipeline stages, state-machine transition rules,
    /// mandatory audit comments, and document/milestone compliance gates for Deals.
    /// </summary>
    public class DealStageTransitionValidator : IDealStageTransitionValidator
    {
        public static readonly string[] CanonicalStages =
        {
            "Token Paid",
            "Hold",
            "Agreement",
            "Loan Processing",
            "Registration",
            "Closed Won",
            "Lost",
        };

        public static readonly string[] RequiredClosingDocuments =
        {
            "KYC ID",
            "Token Receipt",
            "Allotment Letter",
            "Sale Agreement",
            "RERA Doc",
            "Index II",
        };

        private static readonly Dictionary<string, int> ProgressionOrder = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Token Paid"] = 0,
            ["Agreement"] = 1,
            ["Loan Processing"] = 2,
            ["Registration"] = 3,
            ["Closed Won"] = 4,
        };

        public string? NormalizeStage(string? stage)
        {
            if (string.IsNullOrWhiteSpace(stage)) return null;
            var trimmed = stage.Trim();
            return CanonicalStages.FirstOrDefault(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
        }

        public DealStageValidationResult Validate(
            Deal deal,
            string? targetStageRaw,
            string? lostReason,
            string? comment,
            bool canReopen)
        {
            var nextStage = NormalizeStage(targetStageRaw);
            if (nextStage == null)
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "INVALID_STAGE",
                    $"Invalid deal stage '{targetStageRaw}'. Allowed stages: {string.Join(", ", CanonicalStages)}.");
            }

            var currentStage = NormalizeStage(deal.Status) ?? "Token Paid";
            var trimmedComment = comment?.Trim() ?? string.Empty;
            var trimmedLostReason = lostReason?.Trim() ?? string.Empty;

            if (string.Equals(currentStage, nextStage, StringComparison.Ordinal))
            {
                if (string.Equals(nextStage, "Lost", StringComparison.Ordinal) && string.IsNullOrWhiteSpace(trimmedLostReason))
                {
                    return DealStageValidationResult.Fail(
                        StatusCodes.Status400BadRequest,
                        "LOST_REASON_REQUIRED",
                        "Lost reason is required when marking a deal Lost.",
                        nextStage);
                }
                return DealStageValidationResult.Success(nextStage);
            }

            var isTerminalCurrent = currentStage is "Closed Won" or "Lost";
            if (isTerminalCurrent)
            {
                if (!canReopen)
                {
                    return DealStageValidationResult.Fail(
                        StatusCodes.Status403Forbidden,
                        "REOPEN_FORBIDDEN",
                        $"Deal is in terminal stage '{currentStage}'. Reopening requires the deals.reopen permission.",
                        nextStage);
                }

                if (string.IsNullOrWhiteSpace(trimmedComment))
                {
                    return DealStageValidationResult.Fail(
                        StatusCodes.Status400BadRequest,
                        "COMMENT_REQUIRED",
                        $"A reason/comment is required to reopen a deal from '{currentStage}'.",
                        nextStage);
                }
            }

            if (string.Equals(nextStage, "Lost", StringComparison.Ordinal))
            {
                if (string.IsNullOrWhiteSpace(trimmedLostReason))
                {
                    return DealStageValidationResult.Fail(
                        StatusCodes.Status400BadRequest,
                        "LOST_REASON_REQUIRED",
                        "Lost reason is required when marking a deal Lost.",
                        nextStage);
                }
                return DealStageValidationResult.Success(nextStage);
            }

            // Transition comment checks for non-terminal backward moves or skipped stages
            if (!isTerminalCurrent && RequiresTransitionComment(currentStage, nextStage) && string.IsNullOrWhiteSpace(trimmedComment))
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "COMMENT_REQUIRED",
                    $"A reason/comment is required when moving from '{currentStage}' to '{nextStage}'.",
                    nextStage);
            }

            // Business & compliance gates for target stage entry
            var missing = CollectStageGateFailures(deal, nextStage);
            if (missing.Count > 0)
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "STAGE_GATE_FAILED",
                    $"Cannot move booking to '{nextStage}' until all compliance and payment requirements are met.",
                    nextStage,
                    missing);
            }

            return DealStageValidationResult.Success(nextStage);
        }

        private static bool RequiresTransitionComment(string currentStage, string nextStage)
        {
            if (string.Equals(nextStage, "Hold", StringComparison.Ordinal))
            {
                // Hold is allowed from any active pre-closing stage without mandatory comment
                return false;
            }

            if (string.Equals(currentStage, "Hold", StringComparison.Ordinal))
            {
                // Hold -> Agreement is sequential forward; backward to Token Paid or skipping further requires comment
                return !string.Equals(nextStage, "Agreement", StringComparison.Ordinal);
            }

            if (ProgressionOrder.TryGetValue(currentStage, out var curIdx) &&
                ProgressionOrder.TryGetValue(nextStage, out var nextIdx))
            {
                // diff == 1 is sequential forward; backward (< 0) or skip (> 1) requires comment
                return (nextIdx - curIdx) != 1;
            }

            return false;
        }

        private static List<string> CollectStageGateFailures(Deal deal, string targetStage)
        {
            var missing = new List<string>();
            var docs = deal.Documents ?? new List<DealDocument>();
            var milestones = deal.PaymentMilestones ?? new List<DealPaymentMilestone>();

            bool IsDocVerified(string docType) =>
                docs.Any(d => string.Equals(d.DocumentType, docType, StringComparison.OrdinalIgnoreCase) && d.IsVerified);

            switch (targetStage)
            {
                case "Agreement":
                    if (deal.AgreedPrice <= 0)
                        missing.Add("Set Agreed Price greater than ₹0");
                    if (!(deal.PropertyId is > 0))
                        missing.Add("Link a Property to this booking");
                    if (!(deal.BuyerContactId is > 0 || deal.LeadId is > 0))
                        missing.Add("Link a Buyer Contact or Buyer Lead");
                    if (!IsDocVerified("KYC ID"))
                        missing.Add("Verify document: KYC ID");
                    if (!IsDocVerified("Token Receipt"))
                        missing.Add("Verify document: Token Receipt");
                    break;

                case "Loan Processing":
                    if (!IsDocVerified("Sale Agreement"))
                        missing.Add("Verify document: Sale Agreement");
                    break;

                case "Registration":
                    if (!IsDocVerified("Sale Agreement"))
                        missing.Add("Verify document: Sale Agreement");
                    if (!IsDocVerified("RERA Doc"))
                        missing.Add("Verify document: RERA Doc");

                    foreach (var overdue in milestones.Where(m => string.Equals(m.Status, "Overdue", StringComparison.OrdinalIgnoreCase)))
                    {
                        missing.Add($"Clear overdue milestone: {overdue.MilestoneTitle}");
                    }

                    var todayUtc = DateTime.UtcNow.Date;
                    foreach (var due in milestones.Where(m =>
                        m.DueDate.HasValue &&
                        m.DueDate.Value.Date <= todayUtc &&
                        !string.Equals(m.Status, "Paid", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(m.Status, "Overdue", StringComparison.OrdinalIgnoreCase)))
                    {
                        missing.Add($"Pay scheduled milestone: {due.MilestoneTitle}");
                    }

                    if (deal.AgreedPrice > 0)
                    {
                        var totalPaid = milestones.Sum(m => m.AmountPaid);
                        var required80 = Math.Round(deal.AgreedPrice * 0.80m, 2);
                        if (totalPaid < required80)
                        {
                            missing.Add($"Collect at least 80% of Agreed Price (Paid ₹{totalPaid:N0} of ₹{required80:N0} required)");
                        }
                    }
                    break;

                case "Closed Won":
                    foreach (var docType in RequiredClosingDocuments)
                    {
                        if (!IsDocVerified(docType))
                            missing.Add($"Verify document: {docType}");
                    }

                    if (deal.AgreedPrice <= 0)
                    {
                        missing.Add("Set Agreed Price greater than ₹0");
                    }

                    foreach (var pending in milestones.Where(m =>
                        string.Equals(m.Status, "Pending", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(m.Status, "Overdue", StringComparison.OrdinalIgnoreCase)))
                    {
                        missing.Add($"Complete {pending.Status.ToLowerInvariant()} milestone: {pending.MilestoneTitle}");
                    }

                    var paidSum = milestones.Sum(m => m.AmountPaid);
                    if (deal.AgreedPrice > 0 && Math.Abs(paidSum - deal.AgreedPrice) > 0.01m)
                    {
                        missing.Add($"Total paid across milestones (₹{paidSum:N0}) must equal Agreed Price (₹{deal.AgreedPrice:N0})");
                    }
                    break;
            }

            return missing;
        }
    }
}
