using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.Models;

namespace RealEstateCRM.Services
{
    public interface ILeadSyncRoundRobinService
    {
        Task<int?> ResolveAndAdvanceNextOwnerAsync(string sourceCode, CancellationToken cancellationToken = default);
        Task<int?> PeekNextOwnerIdAsync(int sourceId, CancellationToken cancellationToken = default);
    }

    public class LeadSyncRoundRobinService : ILeadSyncRoundRobinService
    {
        private readonly RealEstateDbContext _db;

        public LeadSyncRoundRobinService(RealEstateDbContext db)
        {
            _db = db;
        }

        public async Task<int?> ResolveAndAdvanceNextOwnerAsync(string sourceCode, CancellationToken cancellationToken = default)
        {
            var source = await _db.LeadSyncSources.AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsActive && s.Code.ToLower() == sourceCode.ToLower(), cancellationToken);

            if (source == null) return null;

            var assignments = await _db.LeadSyncSourceAssignments
                .Where(a => a.SourceId == source.Id)
                .Join(_db.Users.Where(u => u.IsActive), a => a.UserId, u => u.Id, (a, u) => new { a.UserId, a.SortOrder })
                .OrderBy(x => x.SortOrder).ThenBy(x => x.UserId)
                .ToListAsync(cancellationToken);

            if (assignments.Count == 0)
            {
                return await _db.Users.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.Id).Select(u => (int?)u.Id).FirstOrDefaultAsync(cancellationToken);
            }

            var state = await _db.LeadSyncRoundRobinStates.FirstOrDefaultAsync(s => s.SourceId == source.Id, cancellationToken);
            if (state == null)
            {
                state = new LeadSyncRoundRobinState { SourceId = source.Id, NextIndex = 0, UpdatedAt = DateTime.UtcNow };
                _db.LeadSyncRoundRobinStates.Add(state);
                await _db.SaveChangesAsync(cancellationToken);
            }

            var count = assignments.Count;
            var pickIdx = ((state.NextIndex % count) + count) % count;
            var ownerId = assignments[pickIdx].UserId;

            state.NextIndex = (pickIdx + 1) % count;
            state.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            return ownerId;
        }

        public async Task<int?> PeekNextOwnerIdAsync(int sourceId, CancellationToken cancellationToken = default)
        {
            var assignments = await _db.LeadSyncSourceAssignments
                .Where(a => a.SourceId == sourceId)
                .Join(_db.Users.Where(u => u.IsActive), a => a.UserId, u => u.Id, (a, u) => new { a.UserId, a.SortOrder })
                .OrderBy(x => x.SortOrder).ThenBy(x => x.UserId)
                .ToListAsync(cancellationToken);

            if (assignments.Count == 0) return null;
            var state = await _db.LeadSyncRoundRobinStates.AsNoTracking().FirstOrDefaultAsync(s => s.SourceId == sourceId, cancellationToken);
            var index = state?.NextIndex ?? 0;
            var pickIdx = ((index % assignments.Count) + assignments.Count) % assignments.Count;
            return assignments[pickIdx].UserId;
        }
    }
}
