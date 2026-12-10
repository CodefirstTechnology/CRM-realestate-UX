using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using RealEstateCRM.DATA;
using RealEstateCRM.Models;

namespace RealEstateCRM.Helpers
{
    internal static class ActivityCapture
    {
        internal sealed class PendingActivity
        {
            public ActivityLog Activity { get; init; } = null!;
            public EntityEntry? SourceEntry { get; init; }
        }

        internal sealed class CaptureBatch
        {
            internal List<PendingActivity> Items { get; } = new();
        }

        public static CaptureBatch Capture(RealEstateDbContext db)
        {
            var batch = new CaptureBatch();
            var actorId = db.AuditUserId;
            var actorName = actorId.HasValue
                ? db.Users.AsNoTracking().Where(u => u.Id == actorId.Value).Select(u => u.FullName).FirstOrDefault() ?? "System"
                : "System";

            foreach (var entry in db.ChangeTracker.Entries<Property>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = "property",
                            ActionType = "created",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            Message = $"{actorName} listed property {entry.Entity.Title}",
                        }
                    });
                }
                else if (entry.State == EntityState.Modified)
                {
                    var statusProp = entry.Property(p => p.Status);
                    if (statusProp.IsModified && !Equals(statusProp.OriginalValue, statusProp.CurrentValue))
                    {
                        batch.Items.Add(new PendingActivity
                        {
                            Activity = new ActivityLog
                            {
                                EntityType = "property",
                                EntityId = entry.Entity.Id,
                                ActionType = "status_changed",
                                ActorUserId = actorId,
                                ActorName = actorName,
                                FieldName = "status",
                                OldValue = statusProp.OriginalValue,
                                NewValue = statusProp.CurrentValue,
                                Message = $"{actorName} changed property status from {statusProp.OriginalValue} to {statusProp.CurrentValue}",
                            }
                        });
                    }
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<Lead>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = "lead",
                            ActionType = "created",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            Message = $"{actorName} created buyer lead {entry.Entity.FirstName} {entry.Entity.LastName}".Trim(),
                        }
                    });
                }
                else if (entry.State == EntityState.Modified)
                {
                    var statusProp = entry.Property(l => l.Status);
                    if (statusProp.IsModified && !Equals(statusProp.OriginalValue, statusProp.CurrentValue))
                    {
                        batch.Items.Add(new PendingActivity
                        {
                            Activity = new ActivityLog
                            {
                                EntityType = "lead",
                                EntityId = entry.Entity.Id,
                                ActionType = "status_changed",
                                ActorUserId = actorId,
                                ActorName = actorName,
                                FieldName = "status",
                                OldValue = statusProp.OriginalValue,
                                NewValue = statusProp.CurrentValue,
                                Message = $"{actorName} moved lead status to {statusProp.CurrentValue}",
                            }
                        });
                    }
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<SiteVisit>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = "lead",
                            EntityId = entry.Entity.LeadId,
                            ActionType = "site_visit_scheduled",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            RelatedRecordType = "site_visit",
                            Message = $"{actorName} scheduled a site visit ({entry.Entity.VisitCode}) for {entry.Entity.ScheduledAt:dd MMM yyyy HH:mm}",
                        }
                    });
                }
                else if (entry.State == EntityState.Modified)
                {
                    var statusProp = entry.Property(v => v.VisitStatus);
                    if (statusProp.IsModified && !Equals(statusProp.OriginalValue, statusProp.CurrentValue))
                    {
                        batch.Items.Add(new PendingActivity
                        {
                            Activity = new ActivityLog
                            {
                                EntityType = "lead",
                                EntityId = entry.Entity.LeadId,
                                ActionType = "site_visit_updated",
                                ActorUserId = actorId,
                                ActorName = actorName,
                                RelatedRecordType = "site_visit",
                                RelatedRecordId = entry.Entity.Id,
                                FieldName = "visit_status",
                                OldValue = statusProp.OriginalValue,
                                NewValue = statusProp.CurrentValue,
                                Message = $"{actorName} marked site visit {entry.Entity.VisitCode} as {statusProp.CurrentValue}",
                            }
                        });
                    }
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<Deal>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = "deal",
                            ActionType = "created",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            Message = $"{actorName} created booking {entry.Entity.DealNumber}",
                        }
                    });
                }
                else if (entry.State == EntityState.Modified)
                {
                    var statusProp = entry.Property(d => d.Status);
                    if (statusProp.IsModified && !Equals(statusProp.OriginalValue, statusProp.CurrentValue))
                    {
                        batch.Items.Add(new PendingActivity
                        {
                            Activity = new ActivityLog
                            {
                                EntityType = "deal",
                                EntityId = entry.Entity.Id,
                                ActionType = "status_changed",
                                ActorUserId = actorId,
                                ActorName = actorName,
                                FieldName = "status",
                                OldValue = statusProp.OriginalValue,
                                NewValue = statusProp.CurrentValue,
                                Message = $"{actorName} moved booking stage to {statusProp.CurrentValue}",
                            }
                        });
                    }
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<FollowUpTask>())
            {
                if (entry.State == EntityState.Added && entry.Entity.RelatedLeadId is > 0)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = "lead",
                            EntityId = entry.Entity.RelatedLeadId.Value,
                            ActionType = "task_added",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            RelatedRecordType = "follow_up",
                            Message = $"{actorName} scheduled follow-up: {entry.Entity.Title}",
                        }
                    });
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<Note>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = entry.Entity.EntityType.ToLowerInvariant(),
                            EntityId = entry.Entity.EntityId,
                            ActionType = "note_added",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            RelatedRecordType = "note",
                            Message = $"{actorName} added a note: {entry.Entity.Title}",
                        }
                    });
                }
            }

            foreach (var entry in db.ChangeTracker.Entries<Comment>())
            {
                if (entry.State == EntityState.Added)
                {
                    batch.Items.Add(new PendingActivity
                    {
                        SourceEntry = entry,
                        Activity = new ActivityLog
                        {
                            EntityType = entry.Entity.EntityType.ToLowerInvariant(),
                            EntityId = entry.Entity.EntityId,
                            ActionType = "comment_added",
                            ActorUserId = actorId,
                            ActorName = actorName,
                            RelatedRecordType = "comment",
                            Message = $"{actorName} commented: {entry.Entity.Body}",
                        }
                    });
                }
            }

            return batch;
        }

        public static void Flush(RealEstateDbContext db, CaptureBatch batch)
        {
            if (batch.Items.Count == 0) return;

            var utc = DateTime.UtcNow;
            foreach (var pending in batch.Items)
            {
                var activity = pending.Activity;
                if (activity.EntityId <= 0 && pending.SourceEntry != null)
                {
                    activity.EntityId = pending.SourceEntry.Entity switch
                    {
                        Property p => p.Id,
                        Lead l => l.Id,
                        Deal d => d.Id,
                        Contact c => c.Id,
                        _ => 0,
                    };
                }

                if (activity.EntityId <= 0) continue;

                if (activity.RelatedRecordId is <= 0 && pending.SourceEntry != null && !string.IsNullOrEmpty(activity.RelatedRecordType))
                {
                    activity.RelatedRecordId = pending.SourceEntry.Entity switch
                    {
                        SiteVisit sv => sv.Id,
                        FollowUpTask t => t.Id,
                        Note n => n.Id,
                        Comment cm => cm.Id,
                        _ => null,
                    };
                }

                activity.CreatedAt = utc;
                db.ActivityLogs.Add(activity);

                if (activity.EntityType == "lead")
                {
                    db.LeadActivities.Add(new LeadActivity
                    {
                        LeadId = activity.EntityId,
                        ActivityType = activity.ActionType,
                        Message = activity.Message,
                        ActorUserId = activity.ActorUserId,
                        ActorName = activity.ActorName,
                        CreatedAt = utc,
                    });
                }
            }
        }
    }
}
