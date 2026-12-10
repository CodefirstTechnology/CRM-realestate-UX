using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Hubs;

namespace RealEstateCRM.Services
{
    public class FollowUpSlaWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<FollowUpSlaWorker> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromSeconds(60);

        public FollowUpSlaWorker(IServiceScopeFactory scopeFactory, ILogger<FollowUpSlaWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("[RealEstate SLA Worker] Follow-up SLA Escalation Worker started.");
            using var timer = new PeriodicTimer(_checkInterval);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessFollowUpSlaAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[RealEstate SLA Worker] Error during SLA check.");
                }

                if (!await timer.WaitForNextTickAsync(stoppingToken)) break;
            }
        }

        private async Task ProcessFollowUpSlaAsync(CancellationToken ct)
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<RealEstateDbContext>();
            var hubContext = scope.ServiceProvider.GetRequiredService<IHubContext<UserStatusHub>>();

            var nowUtc = DateTime.UtcNow;
            var dueTasks = await db.FollowUpTasks
                .Where(t => t.IsActive &&
                            t.AssigneeUserId.HasValue &&
                            t.Status != "Completed" &&
                            t.Status != "Cancelled" &&
                            t.DueAt <= nowUtc)
                .ToListAsync(ct);

            if (dueTasks.Count == 0) return;

            var leadIds = dueTasks.Where(t => t.RelatedLeadId.HasValue).Select(t => t.RelatedLeadId!.Value).Distinct().ToList();
            var userIds = dueTasks.Select(t => t.AssigneeUserId!.Value).Distinct().ToList();

            var leads = await db.Leads.AsNoTracking()
                .Where(l => leadIds.Contains(l.Id))
                .Select(l => new { l.Id, Name = (l.FirstName + " " + l.LastName).Trim(), l.Mobile })
                .ToDictionaryAsync(l => l.Id, ct);

            var users = await db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.Email })
                .ToDictionaryAsync(u => u.Id, ct);

            bool changed = false;
            foreach (var task in dueTasks)
            {
                var lead = task.RelatedLeadId.HasValue && leads.TryGetValue(task.RelatedLeadId.Value, out var l) ? l : null;
                users.TryGetValue(task.AssigneeUserId!.Value, out var assignee);
                var overdueMinutes = (int)Math.Max(0, Math.Floor((nowUtc - task.DueAt).TotalMinutes));
                var leadCode = task.RelatedLeadId.HasValue ? $"L{task.RelatedLeadId.Value:D4}" : $"T{task.Id:D4}";

                bool isInitial = task.FirstDueAlertSentAt == null;
                bool needsRepetition = task.LastRepetitionAlertSentAt == null || (nowUtc - task.LastRepetitionAlertSentAt.Value).TotalMinutes >= 30;

                if (isInitial || needsRepetition)
                {
                    await hubContext.Clients.Group($"User_{task.AssigneeUserId.Value}")
                        .SendAsync("FollowUpReminderPopup", new FollowUpPopupEventDto
                        {
                            TaskId = task.Id,
                            LeadId = task.RelatedLeadId,
                            LeadFormattedId = leadCode,
                            BuyerName = lead?.Name ?? "Follow-up Task",
                            Mobile = lead?.Mobile ?? string.Empty,
                            TaskTitle = task.Title,
                            DueDate = task.DueAt,
                            MinutesOverdue = overdueMinutes,
                            IsInitialDue = isInitial,
                        }, ct);

                    task.FirstDueAlertSentAt ??= nowUtc;
                    task.LastRepetitionAlertSentAt = nowUtc;
                    changed = true;
                }

                await hubContext.Clients.Group(UserStatusHub.AdminsGroupName)
                    .SendAsync("FollowUpAdminEscalation", new FollowUpAdminEscalationDto
                    {
                        TaskId = task.Id,
                        LeadId = task.RelatedLeadId,
                        LeadFormattedId = leadCode,
                        BuyerName = lead?.Name ?? "Follow-up Task",
                        AgentName = assignee?.FullName ?? assignee?.Email ?? "Property Advisor",
                        AgentUserId = task.AssigneeUserId.Value,
                        TaskTitle = task.Title,
                        DueDate = task.DueAt,
                        MinutesOverdue = overdueMinutes,
                        Severity = overdueMinutes >= 60 ? "CRITICAL" : "OVERDUE",
                        EscalatedAt = task.EscalatedToAdminAt ?? nowUtc,
                    }, ct);

                if (!task.IsEscalatedToAdmin)
                {
                    task.IsEscalatedToAdmin = true;
                    task.EscalatedToAdminAt = nowUtc;
                    changed = true;
                }
            }

            if (changed)
            {
                await db.SaveChangesAsync(ct);
            }
        }
    }
}
