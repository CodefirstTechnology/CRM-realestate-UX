using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;

namespace RealEstateCRM.DATA
{
    public class RealEstateDbContext : DbContext, IDataProtectionKeyContext
    {
        public RealEstateDbContext(DbContextOptions<RealEstateDbContext> options) : base(options)
        {
        }

        public int? AuditUserId { get; set; }
        public string? DealStageChangeComment { get; set; }

        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<CompanyProfile> CompanyProfiles { get; set; }

        public DbSet<Locality> Localities { get; set; }
        public DbSet<LeadSource> LeadSources { get; set; }
        public DbSet<LeadStatus> LeadStatuses { get; set; }

        public DbSet<Contact> Contacts { get; set; }
        public DbSet<Property> Properties { get; set; }
        public DbSet<PropertyMedia> PropertyMedias { get; set; }

        public DbSet<Lead> Leads { get; set; }
        public DbSet<WhatsAppMessage> WhatsAppMessages { get; set; }
        public DbSet<LeadHistory> LeadHistories { get; set; }
        public DbSet<LeadActivity> LeadActivities { get; set; }
        public DbSet<ActivityLog> ActivityLogs { get; set; }

        public DbSet<LeadSyncSource> LeadSyncSources { get; set; }
        public DbSet<LeadSyncSourceConfig> LeadSyncSourceConfigs { get; set; }
        public DbSet<LeadSyncSourceAssignment> LeadSyncSourceAssignments { get; set; }
        public DbSet<LeadSyncRoundRobinState> LeadSyncRoundRobinStates { get; set; }
        public DbSet<LeadSyncLog> LeadSyncLogs { get; set; }

        public DbSet<SiteVisit> SiteVisits { get; set; }

        public DbSet<Deal> Deals { get; set; }
        public DbSet<DealStageHistory> DealStageHistories { get; set; }
        public DbSet<DealPaymentMilestone> DealPaymentMilestones { get; set; }
        public DbSet<DealDocument> DealDocuments { get; set; }

        public DbSet<FollowUpTask> FollowUpTasks { get; set; }
        public DbSet<Note> Notes { get; set; }
        public DbSet<Comment> Comments { get; set; }

        public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<User>().HasIndex(u => u.Email).IsUnique();
            modelBuilder.Entity<User>()
                .HasOne(u => u.Role).WithMany().HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<User>().Property(e => e.Id).UseIdentityByDefaultColumn();

            modelBuilder.Entity<Role>().HasIndex(r => r.Name).IsUnique();
            modelBuilder.Entity<Role>().Property(e => e.Id).UseIdentityAlwaysColumn();

            modelBuilder.Entity<Permission>().HasIndex(p => p.Code).IsUnique();
            modelBuilder.Entity<Permission>().Property(e => e.Id).UseIdentityAlwaysColumn();

            modelBuilder.Entity<RolePermission>()
                .HasKey(rp => new { rp.RoleId, rp.PermissionId });
            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Role).WithMany().HasForeignKey(rp => rp.RoleId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<RolePermission>()
                .HasOne(rp => rp.Permission).WithMany().HasForeignKey(rp => rp.PermissionId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Locality>().HasIndex(l => new { l.Name, l.City }).IsUnique();
            modelBuilder.Entity<Locality>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadSource>().HasIndex(s => s.Name).IsUnique();
            modelBuilder.Entity<LeadSource>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadStatus>().HasIndex(s => s.Name).IsUnique();
            modelBuilder.Entity<LeadStatus>().Property(e => e.Id).UseIdentityAlwaysColumn();

            modelBuilder.Entity<Contact>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<Contact>()
                .HasOne(c => c.OwnerUser).WithMany().HasForeignKey(c => c.OwnerUserId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Contact>().HasIndex(c => c.ContactType);

            modelBuilder.Entity<Property>().Property(e => e.Id).UseIdentityByDefaultColumn();
            modelBuilder.Entity<Property>().HasIndex(p => p.PropertyCode).IsUnique();
            modelBuilder.Entity<Property>().HasIndex(p => new { p.Status, p.PropertyType, p.TransactionType, p.City });
            modelBuilder.Entity<Property>()
                .HasOne(p => p.OwnerContact).WithMany().HasForeignKey(p => p.OwnerContactId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Property>()
                .HasOne(p => p.AssignedAgent).WithMany().HasForeignKey(p => p.AssignedAgentId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<PropertyMedia>().Property(e => e.Id).UseIdentityByDefaultColumn();
            modelBuilder.Entity<PropertyMedia>()
                .HasOne(m => m.Property).WithMany(p => p.Media).HasForeignKey(m => m.PropertyId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Lead>().Property(e => e.Id).UseIdentityByDefaultColumn();
            modelBuilder.Entity<Lead>().HasIndex(l => new { l.IsActive, l.Status, l.LeadOwnerId });
            modelBuilder.Entity<Lead>().HasIndex(l => l.ExternalLeadId);
            modelBuilder.Entity<Lead>().HasIndex(l => l.WaId);
            modelBuilder.Entity<Lead>()
                .HasOne(l => l.LeadOwner).WithMany().HasForeignKey(l => l.LeadOwnerId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Lead>()
                .HasOne(l => l.MatchedProperty).WithMany().HasForeignKey(l => l.MatchedPropertyId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<WhatsAppMessage>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<WhatsAppMessage>().HasIndex(m => m.WaMessageId).IsUnique();
            modelBuilder.Entity<WhatsAppMessage>().HasIndex(m => new { m.LeadId, m.CreatedAt });
            modelBuilder.Entity<WhatsAppMessage>()
                .HasOne(m => m.Lead).WithMany().HasForeignKey(m => m.LeadId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<WhatsAppMessage>()
                .HasOne(m => m.SentByUser).WithMany().HasForeignKey(m => m.SentByUserId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<LeadHistory>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadHistory>().HasIndex(h => h.LeadId);
            modelBuilder.Entity<LeadActivity>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadActivity>().HasIndex(a => new { a.LeadId, a.CreatedAt });
            modelBuilder.Entity<ActivityLog>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<ActivityLog>().HasIndex(a => new { a.EntityType, a.EntityId, a.CreatedAt });

            modelBuilder.Entity<LeadSyncSource>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadSyncSource>().HasIndex(s => s.Code).IsUnique();
            modelBuilder.Entity<LeadSyncSource>().HasIndex(s => s.MarkerName).IsUnique();
            modelBuilder.Entity<LeadSyncSourceConfig>()
                .HasOne(c => c.Source).WithOne(s => s.Config).HasForeignKey<LeadSyncSourceConfig>(c => c.SourceId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LeadSyncRoundRobinState>()
                .HasOne(r => r.Source).WithOne(s => s.RoundRobinState).HasForeignKey<LeadSyncRoundRobinState>(r => r.SourceId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LeadSyncSourceAssignment>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<LeadSyncSourceAssignment>().HasIndex(a => new { a.SourceId, a.UserId }).IsUnique();
            modelBuilder.Entity<LeadSyncSourceAssignment>()
                .HasOne(a => a.Source).WithMany(s => s.Assignments).HasForeignKey(a => a.SourceId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LeadSyncSourceAssignment>()
                .HasOne(a => a.User).WithMany().HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<LeadSyncLog>().Property(e => e.Id).UseIdentityAlwaysColumn();

            modelBuilder.Entity<SiteVisit>().Property(e => e.Id).UseIdentityByDefaultColumn();
            modelBuilder.Entity<SiteVisit>().HasIndex(v => v.VisitCode).IsUnique();
            modelBuilder.Entity<SiteVisit>().HasIndex(v => new { v.ScheduledAt, v.VisitStatus });
            modelBuilder.Entity<SiteVisit>()
                .HasOne(v => v.Lead).WithMany().HasForeignKey(v => v.LeadId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<SiteVisit>()
                .HasOne(v => v.Property).WithMany().HasForeignKey(v => v.PropertyId).OnDelete(DeleteBehavior.Cascade);
            modelBuilder.Entity<SiteVisit>()
                .HasOne(v => v.Agent).WithMany().HasForeignKey(v => v.AgentId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Deal>().Property(e => e.Id).UseIdentityByDefaultColumn();
            modelBuilder.Entity<Deal>().HasIndex(d => d.DealNumber).IsUnique();
            modelBuilder.Entity<Deal>().HasIndex(d => new { d.IsActive, d.Status, d.DealOwnerId });
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.Lead).WithMany().HasForeignKey(d => d.LeadId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.BuyerContact).WithMany().HasForeignKey(d => d.BuyerContactId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.Property).WithMany().HasForeignKey(d => d.PropertyId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.DealOwner).WithMany().HasForeignKey(d => d.DealOwnerId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<Deal>()
                .HasOne(d => d.SourceSiteVisit).WithMany().HasForeignKey(d => d.SourceSiteVisitId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<DealStageHistory>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<DealStageHistory>().HasIndex(h => new { h.DealId, h.ChangedAt });
            modelBuilder.Entity<DealStageHistory>()
                .HasOne(h => h.Deal).WithMany().HasForeignKey(h => h.DealId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DealPaymentMilestone>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<DealPaymentMilestone>()
                .HasOne(m => m.Deal).WithMany(d => d.PaymentMilestones).HasForeignKey(m => m.DealId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DealDocument>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<DealDocument>()
                .HasOne(doc => doc.Deal).WithMany(d => d.Documents).HasForeignKey(doc => doc.DealId).OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<FollowUpTask>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<FollowUpTask>().HasIndex(t => new { t.IsActive, t.Status, t.DueAt });
            modelBuilder.Entity<FollowUpTask>()
                .HasOne(t => t.AssigneeUser).WithMany().HasForeignKey(t => t.AssigneeUserId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<FollowUpTask>()
                .HasOne(t => t.RelatedLead).WithMany().HasForeignKey(t => t.RelatedLeadId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<FollowUpTask>()
                .HasOne(t => t.RelatedSiteVisit).WithMany().HasForeignKey(t => t.RelatedSiteVisitId).OnDelete(DeleteBehavior.SetNull);
            modelBuilder.Entity<FollowUpTask>()
                .HasOne(t => t.RelatedDeal).WithMany().HasForeignKey(t => t.RelatedDealId).OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Note>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<Note>().HasIndex(n => new { n.EntityType, n.EntityId });
            modelBuilder.Entity<Comment>().Property(e => e.Id).UseIdentityAlwaysColumn();
            modelBuilder.Entity<Comment>().HasIndex(c => new { c.EntityType, c.EntityId });
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            try
            {
                AppendLeadHistorySnapshots();
                AppendDealStageHistoryRecords();
                StampAuditTimestamps();
                var batch = ActivityCapture.Capture(this);
                var result = base.SaveChanges(acceptAllChangesOnSuccess);
                ActivityCapture.Flush(this, batch);
                if (ChangeTracker.HasChanges())
                {
                    result += base.SaveChanges(acceptAllChangesOnSuccess);
                }
                return result;
            }
            finally
            {
                AuditUserId = null;
                DealStageChangeComment = null;
            }
        }

        public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            try
            {
                AppendLeadHistorySnapshots();
                AppendDealStageHistoryRecords();
                StampAuditTimestamps();
                var batch = ActivityCapture.Capture(this);
                var result = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
                ActivityCapture.Flush(this, batch);
                if (ChangeTracker.HasChanges())
                {
                    result += await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
                }
                return result;
            }
            finally
            {
                AuditUserId = null;
                DealStageChangeComment = null;
            }
        }

        private void AppendLeadHistorySnapshots()
        {
            var utc = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries<Lead>())
            {
                if (entry.State != EntityState.Modified) continue;
                var o = entry.OriginalValues;
                LeadHistories.Add(new LeadHistory
                {
                    LeadId = entry.Entity.Id,
                    ArchivedAt = utc,
                    FirstName = (string)(o[nameof(Lead.FirstName)] ?? string.Empty),
                    LastName = (string)(o[nameof(Lead.LastName)] ?? string.Empty),
                    Mobile = (string)(o[nameof(Lead.Mobile)] ?? string.Empty),
                    Email = (string)(o[nameof(Lead.Email)] ?? string.Empty),
                    Status = (string)(o[nameof(Lead.Status)] ?? string.Empty),
                    LeadOwnerId = (int?)o[nameof(Lead.LeadOwnerId)],
                    LostReason = (string)(o[nameof(Lead.LostReason)] ?? string.Empty),
                    CreatedBy = AuditUserId,
                    UpdatedBy = AuditUserId,
                });
            }
        }

        private void AppendDealStageHistoryRecords()
        {
            var utc = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries<Deal>())
            {
                if (entry.State != EntityState.Modified) continue;
                var statusProp = entry.Property(d => d.Status);
                if (!statusProp.IsModified) continue;
                var oldStage = statusProp.OriginalValue ?? string.Empty;
                var newStage = statusProp.CurrentValue ?? string.Empty;
                if (string.Equals(oldStage, newStage, StringComparison.Ordinal)) continue;

                DealStageHistories.Add(new DealStageHistory
                {
                    DealId = entry.Entity.Id,
                    PreviousStage = oldStage,
                    NewStage = newStage,
                    ChangedByUserId = AuditUserId,
                    ChangedAt = utc,
                    Comment = DealStageChangeComment?.Trim() ?? string.Empty,
                });
            }
        }

        private void StampAuditTimestamps()
        {
            var utc = DateTime.UtcNow;
            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State == EntityState.Added)
                {
                    if (entry.Entity is IAuditableByUser addedAuditable && AuditUserId.HasValue)
                    {
                        addedAuditable.CreatedBy ??= AuditUserId;
                        addedAuditable.UpdatedBy ??= AuditUserId;
                    }

                    switch (entry.Entity)
                    {
                        case IMasterDataEntity m:
                            m.CreatedAt = utc; m.UpdatedAt = utc; m.LastModified = utc; break;
                        case User u:
                            if (u.CreatedAt == default) u.CreatedAt = utc;
                            if (u.UpdatedAt == default) u.UpdatedAt = utc;
                            break;
                        case Contact c:
                            c.CreatedAt = utc; c.UpdatedAt = utc; break;
                        case Property p:
                            p.CreatedAt = utc; p.UpdatedAt = utc; break;
                        case PropertyMedia pm:
                            pm.CreatedAt = utc; break;
                        case Lead l:
                            if (l.CreatedAt == default) l.CreatedAt = utc;
                            l.UpdatedAt = utc;
                            break;
                        case LeadActivity la:
                            if (la.CreatedAt == default) la.CreatedAt = utc;
                            break;
                        case SiteVisit sv:
                            sv.CreatedAt = utc; sv.UpdatedAt = utc; break;
                        case Deal d:
                            d.CreatedAt = utc; d.UpdatedAt = utc; break;
                        case DealPaymentMilestone dpm:
                            dpm.CreatedAt = utc; dpm.UpdatedAt = utc; break;
                        case DealDocument dd:
                            if (dd.UploadedAt == default) dd.UploadedAt = utc;
                            break;
                        case FollowUpTask t:
                            t.CreatedAt = utc; t.UpdatedAt = utc; break;
                        case Note n:
                            n.CreatedAt = utc; n.UpdatedAt = utc; break;
                        case Comment cm:
                            cm.CreatedAt = utc; cm.UpdatedAt = utc; break;
                    }
                }
                else if (entry.State == EntityState.Modified)
                {
                    if (entry.Entity is IAuditableByUser modAuditable && AuditUserId.HasValue)
                    {
                        modAuditable.UpdatedBy = AuditUserId;
                    }

                    switch (entry.Entity)
                    {
                        case IMasterDataEntity m:
                            m.UpdatedAt = utc; m.LastModified = utc; break;
                        case User u:
                            u.UpdatedAt = utc; break;
                        case Contact c:
                            c.UpdatedAt = utc; break;
                        case Property p:
                            p.UpdatedAt = utc; break;
                        case Lead l:
                            l.UpdatedAt = utc; break;
                        case SiteVisit sv:
                            sv.UpdatedAt = utc; break;
                        case Deal d:
                            d.UpdatedAt = utc; break;
                        case DealPaymentMilestone dpm:
                            dpm.UpdatedAt = utc; break;
                        case FollowUpTask t:
                            t.UpdatedAt = utc; break;
                        case Note n:
                            n.UpdatedAt = utc; break;
                        case Comment cm:
                            cm.UpdatedAt = utc; break;
                    }
                }
            }
        }
    }
}
