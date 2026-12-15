using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public sealed class DealStageValidationContext
    {
        public bool CanReopen { get; init; }
        public string TransactionType { get; init; } = "Buy";
        public string? PropertyStatus { get; init; }
        public string? ConflictingDealDescription { get; init; }
        public IReadOnlyCollection<string> VisitedStages { get; init; } = Array.Empty<string>();
    }

    public interface IDealStageTransitionValidator
    {
        string? NormalizeStage(string? stage);
        DealStageValidationResult Validate(
            Deal deal,
            string? targetStageRaw,
            string? lostReason,
            string? comment,
            DealStageValidationContext context);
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
    /// property locking, mandatory audit comments, and document/milestone compliance gates for Deals.
    /// </summary>
    public class DealStageTransitionValidator : IDealStageTransitionValidator
    {
        public static readonly string[] CanonicalStages =
        {
            "Discussion",
            "Token Paid",
            "Hold",
            "Agreement",
            "Loan Processing",
            "Registration",
            "Closed Won",
            "Lost",
        };

        public static readonly string[] RequiredSaleClosingDocuments =
        {
            "KYC ID",
            "Token Receipt",
            "Allotment Letter",
            "Sale Agreement",
            "RERA Doc",
            "Index II",
        };

        public static readonly string[] RequiredRentClosingDocuments =
        {
            "KYC ID",
            "Token Receipt",
            "Sale Agreement",
        };

        private static readonly Dictionary<string, int> ProgressionOrder = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Discussion"] = 0,
            ["Token Paid"] = 1,
            ["Agreement"] = 2,
            ["Loan Processing"] = 3,
            ["Registration"] = 4,
            ["Closed Won"] = 5,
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
            DealStageValidationContext context)
        {
            var nextStage = NormalizeStage(targetStageRaw);
            if (nextStage == null)
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "INVALID_STAGE",
                    $"Invalid deal stage '{targetStageRaw}'. Allowed stages: {string.Join(", ", CanonicalStages)}.");
            }

            var currentStage = NormalizeStage(deal.Status) ?? "Discussion";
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
                if (!context.CanReopen)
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

            // Entering Hold from Discussion without token requires an explicit comment justifying the unpaid hold
            if (string.Equals(currentStage, "Discussion", StringComparison.Ordinal) &&
                string.Equals(nextStage, "Hold", StringComparison.Ordinal) &&
                deal.TokenAmount <= 0 &&
                string.IsNullOrWhiteSpace(trimmedComment))
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "COMMENT_REQUIRED",
                    "A reason/comment is required to place a property on Hold from Discussion without a token payment.",
                    nextStage);
            }

            // Transition comment checks for backward movement or skipped intermediate stages
            if (!isTerminalCurrent && RequiresTransitionComment(currentStage, nextStage) && string.IsNullOrWhiteSpace(trimmedComment))
            {
                return DealStageValidationResult.Fail(
                    StatusCodes.Status400BadRequest,
                    "COMMENT_REQUIRED",
                    $"A reason/comment is required when moving from '{currentStage}' to '{nextStage}'.",
                    nextStage);
            }

            // Business & compliance gates for target stage entry
            var missing = CollectStageGateFailures(deal, currentStage, nextStage, context);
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
                // Entering Hold from Token Paid..Registration is allowed without comment; Discussion->Hold unpaid check handled above
                return false;
            }

            if (string.Equals(currentStage, "Hold", StringComparison.Ordinal))
            {
                // Hold -> Token Paid or Agreement is forward; backward to Discussion or skipping further requires comment
                return nextStage is not ("Token Paid" or "Agreement");
            }

            if (ProgressionOrder.TryGetValue(currentStage, out var curIdx) &&
                ProgressionOrder.TryGetValue(nextStage, out var nextIdx))
            {
                // diff == 1 is sequential forward; backward (< 0) or skip (> 1) requires comment
                return (nextIdx - curIdx) != 1;
            }

            return false;
        }

        private static List<string> CollectStageGateFailures(
            Deal deal,
            string currentStage,
            string targetStage,
            DealStageValidationContext context)
        {
            var missing = new List<string>();
            var docs = deal.Documents ?? new List<DealDocument>();
            var milestones = deal.PaymentMilestones ?? new List<DealPaymentMilestone>();
            var isRent = string.Equals(context.TransactionType, "Rent", StringComparison.OrdinalIgnoreCase);

            bool IsDocVerified(string docType) =>
                docs.Any(d => string.Equals(d.DocumentType, docType, StringComparison.OrdinalIgnoreCase) && d.IsVerified);

            void CheckPropertyAvailableForLock()
            {
                if (!(deal.PropertyId is > 0))
                {
                    missing.Add("Link a Property before locking a booking");
                    return;
                }

                if (!string.IsNullOrWhiteSpace(context.ConflictingDealDescription))
                {
                    missing.Add(context.ConflictingDealDescription);
                    return;
                }

                // From Discussion or Lost, Property.Status must strictly be Available
                if (currentStage is "Discussion" or "Lost" &&
                    !string.Equals(context.PropertyStatus, "Available", StringComparison.OrdinalIgnoreCase))
                {
                    missing.Add($"Property must be Available (currently '{context.PropertyStatus ?? "Unknown"}')");
                }
            }

            switch (targetStage)
            {
                case "Token Paid":
                    if (deal.TokenAmount <= 0)
                        missing.Add("Enter a Token Amount greater than ₹0");
                    if (!deal.TokenPaidAt.HasValue)
                        missing.Add("Provide Token Paid date");
                    if (string.IsNullOrWhiteSpace(deal.TokenPaymentMode))
                        missing.Add("Select Token Payment Mode (RTGS, Cheque, UPI, or Cash)");
                    CheckPropertyAvailableForLock();
                    break;

                case "Hold":
                    if (currentStage is "Discussion" or "Lost")
                    {
                        CheckPropertyAvailableForLock();
                    }
                    break;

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
                    if (currentStage is "Discussion" or "Lost")
                        CheckPropertyAvailableForLock();
                    break;

                case "Loan Processing":
                    if (!IsDocVerified("Sale Agreement"))
                        missing.Add("Verify document: Sale Agreement");
                    if (currentStage is "Discussion" or "Lost")
                        CheckPropertyAvailableForLock();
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

                    if (currentStage is "Discussion" or "Lost")
                        CheckPropertyAvailableForLock();
                    break;

                case "Closed Won":
                    if (!isRent)
                    {
                        var visitedSet = new HashSet<string>(context.VisitedStages, StringComparer.OrdinalIgnoreCase)
                        {
                            currentStage
                        };
                        if (!visitedSet.Contains("Agreement") || !visitedSet.Contains("Registration"))
                        {
                            missing.Add("Sale deals must pass through Agreement and Registration before Closed Won");
                        }
                    }

                    var requiredDocs = isRent ? RequiredRentClosingDocuments : RequiredSaleClosingDocuments;
                    foreach (var docType in requiredDocs)
                    {
                        if (!IsDocVerified(docType))
                            missing.Add($"Verify document: {docType}");
                    }

                    if (deal.AgreedPrice <= 0)
                        missing.Add("Set Agreed Price greater than ₹0");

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
