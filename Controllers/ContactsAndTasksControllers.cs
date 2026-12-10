using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Models;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/contacts")]
    [ApiController]
    public class ContactsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public ContactsController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int userId, [FromQuery] string? contactType = null, [FromQuery] string? search = null)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "contacts.view");
            if (err != null) return err;

            var q = _db.Contacts.AsNoTracking().Include(c => c.OwnerUser).Where(c => c.IsActive);
            if (!string.IsNullOrWhiteSpace(contactType))
                q = q.Where(c => c.ContactType.ToLower() == contactType.Trim().ToLower());

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                q = q.Where(c =>
                    c.FirstName.ToLower().Contains(term) ||
                    c.LastName.ToLower().Contains(term) ||
                    c.Mobile.ToLower().Contains(term) ||
                    c.Email.ToLower().Contains(term) ||
                    c.City.ToLower().Contains(term) ||
                    c.Locality.ToLower().Contains(term));
            }

            var rows = await q.OrderByDescending(c => c.Id)
                .Select(c => new
                {
                    c.Id,
                    c.ContactType,
                    c.Salutation,
                    c.FirstName,
                    c.LastName,
                    fullName = (c.Salutation + " " + c.FirstName + " " + c.LastName).Trim(),
                    c.Mobile,
                    c.AlternateMobile,
                    c.Email,
                    c.City,
                    c.Locality,
                    c.Address,
                    c.PanNumber,
                    c.ReraBrokerId,
                    c.Notes,
                    c.OwnerUserId,
                    ownerName = c.OwnerUser != null ? c.OwnerUser.FullName : "Unassigned",
                    c.CreatedAt,
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] ContactUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "contacts.create");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.FirstName))
                return BadRequest("First name is required.");

            AuditUserValidation.SetAuditUser(_db, userId);
            var entity = new Contact
            {
                ContactType = string.IsNullOrWhiteSpace(dto.ContactType) ? "Buyer" : dto.ContactType.Trim(),
                Salutation = dto.Salutation?.Trim() ?? string.Empty,
                FirstName = dto.FirstName.Trim(),
                LastName = dto.LastName?.Trim() ?? string.Empty,
                Mobile = dto.Mobile?.Trim() ?? string.Empty,
                AlternateMobile = dto.AlternateMobile?.Trim() ?? string.Empty,
                Email = dto.Email?.Trim() ?? string.Empty,
                City = dto.City?.Trim() ?? string.Empty,
                Locality = dto.Locality?.Trim() ?? string.Empty,
                Address = dto.Address?.Trim() ?? string.Empty,
                PanNumber = dto.PanNumber?.Trim() ?? string.Empty,
                ReraBrokerId = dto.ReraBrokerId?.Trim() ?? string.Empty,
                Notes = dto.Notes?.Trim() ?? string.Empty,
                OwnerUserId = dto.OwnerUserId ?? userId,
                IsActive = true,
            };

            await _db.Contacts.AddAsync(entity);
            await _db.SaveChangesAsync();
            return Ok(entity);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] ContactUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "contacts.edit");
            if (err != null) return err;

            var entity = await _db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.ContactType = string.IsNullOrWhiteSpace(dto.ContactType) ? entity.ContactType : dto.ContactType.Trim();
            entity.Salutation = dto.Salutation?.Trim() ?? string.Empty;
            entity.FirstName = dto.FirstName.Trim();
            entity.LastName = dto.LastName?.Trim() ?? string.Empty;
            entity.Mobile = dto.Mobile?.Trim() ?? string.Empty;
            entity.AlternateMobile = dto.AlternateMobile?.Trim() ?? string.Empty;
            entity.Email = dto.Email?.Trim() ?? string.Empty;
            entity.City = dto.City?.Trim() ?? string.Empty;
            entity.Locality = dto.Locality?.Trim() ?? string.Empty;
            entity.Address = dto.Address?.Trim() ?? string.Empty;
            entity.PanNumber = dto.PanNumber?.Trim() ?? string.Empty;
            entity.ReraBrokerId = dto.ReraBrokerId?.Trim() ?? string.Empty;
            entity.Notes = dto.Notes?.Trim() ?? string.Empty;
            entity.OwnerUserId = dto.OwnerUserId;

            await _db.SaveChangesAsync();
            return Ok(entity);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "contacts.delete");
            if (err != null) return err;

            var entity = await _db.Contacts.FirstOrDefaultAsync(c => c.Id == id && c.IsActive);
            if (entity == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            entity.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }

    [Route("api/tasks")]
    [ApiController]
    public class TasksController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public TasksController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int userId, [FromQuery] string? filter = "all")
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "tasks.view");
            if (err != null) return err;

            var isAdmin = await _rbac.IsAdminUserAsync(userId);
            var q = _db.FollowUpTasks.AsNoTracking()
                .Include(t => t.AssigneeUser)
                .Include(t => t.RelatedLead)
                .Include(t => t.RelatedSiteVisit)
                .Include(t => t.RelatedDeal)
                .Where(t => t.IsActive);

            if (!isAdmin) q = q.Where(t => t.AssigneeUserId == userId || t.CreatedBy == userId);

            var nowUtc = DateTime.UtcNow;
            switch ((filter ?? "all").Trim().ToLowerInvariant())
            {
                case "overdue":
                    q = q.Where(t => t.Status != "Completed" && t.Status != "Cancelled" && t.DueAt < nowUtc);
                    break;
                case "today":
                    var start = nowUtc.Date;
                    var end = start.AddDays(1);
                    q = q.Where(t => t.DueAt >= start && t.DueAt < end);
                    break;
                case "completed":
                    q = q.Where(t => t.Status == "Completed");
                    break;
                case "pending":
                    q = q.Where(t => t.Status != "Completed" && t.Status != "Cancelled");
                    break;
            }

            var rows = await q.OrderBy(t => t.Status == "Completed").ThenBy(t => t.DueAt)
                .Select(t => new
                {
                    t.Id,
                    t.Title,
                    t.Description,
                    t.TaskType,
                    t.Status,
                    t.Priority,
                    t.DueAt,
                    t.CompletedAt,
                    isOverdue = t.Status != "Completed" && t.Status != "Cancelled" && t.DueAt < nowUtc,
                    t.IsEscalatedToAdmin,
                    t.AssigneeUserId,
                    assigneeName = t.AssigneeUser != null ? t.AssigneeUser.FullName : "Unassigned",
                    t.RelatedLeadId,
                    relatedLeadName = t.RelatedLead != null ? (t.RelatedLead.FirstName + " " + t.RelatedLead.LastName).Trim() : null,
                    t.RelatedSiteVisitId,
                    relatedVisitCode = t.RelatedSiteVisit != null ? t.RelatedSiteVisit.VisitCode : null,
                    t.RelatedDealId,
                    relatedDealNumber = t.RelatedDeal != null ? t.RelatedDeal.DealNumber : null,
                    t.CreatedAt,
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] FollowUpTaskUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "tasks.create");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Title))
                return BadRequest("Follow-up title is required.");

            AuditUserValidation.SetAuditUser(_db, userId);
            var task = new FollowUpTask
            {
                Title = dto.Title.Trim(),
                Description = dto.Description?.Trim() ?? string.Empty,
                TaskType = string.IsNullOrWhiteSpace(dto.TaskType) ? "Callback" : dto.TaskType.Trim(),
                Status = string.IsNullOrWhiteSpace(dto.Status) ? "Pending" : dto.Status.Trim(),
                Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Medium" : dto.Priority.Trim(),
                DueAt = dto.DueAt.ToUniversalTime(),
                AssigneeUserId = dto.AssigneeUserId ?? userId,
                RelatedLeadId = dto.RelatedLeadId,
                RelatedSiteVisitId = dto.RelatedSiteVisitId,
                RelatedDealId = dto.RelatedDealId,
                IsActive = true,
            };

            await _db.FollowUpTasks.AddAsync(task);
            await _db.SaveChangesAsync();
            return Ok(task);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromQuery] int userId, [FromBody] FollowUpTaskUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "tasks.edit");
            if (err != null) return err;

            var task = await _db.FollowUpTasks.FirstOrDefaultAsync(t => t.Id == id && t.IsActive);
            if (task == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            task.Title = dto.Title.Trim();
            task.Description = dto.Description?.Trim() ?? string.Empty;
            task.TaskType = dto.TaskType.Trim();
            task.Status = dto.Status.Trim();
            task.Priority = dto.Priority.Trim();
            task.DueAt = dto.DueAt.ToUniversalTime();
            task.CompletedAt = task.Status == "Completed" ? DateTime.UtcNow : null;
            task.AssigneeUserId = dto.AssigneeUserId;
            task.RelatedLeadId = dto.RelatedLeadId;
            task.RelatedSiteVisitId = dto.RelatedSiteVisitId;
            task.RelatedDealId = dto.RelatedDealId;

            await _db.SaveChangesAsync();
            return Ok(task);
        }

        [HttpPatch("{id:int}/complete")]
        public async Task<IActionResult> MarkComplete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "tasks.edit");
            if (err != null) return err;

            var task = await _db.FollowUpTasks.FirstOrDefaultAsync(t => t.Id == id && t.IsActive);
            if (task == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            task.Status = "Completed";
            task.CompletedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return Ok(new { task.Id, task.Status, task.CompletedAt });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "tasks.delete");
            if (err != null) return err;

            var task = await _db.FollowUpTasks.FirstOrDefaultAsync(t => t.Id == id && t.IsActive);
            if (task == null) return NotFound();

            AuditUserValidation.SetAuditUser(_db, userId);
            task.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }
    }

    [Route("api/activities")]
    [ApiController]
    public class ActivitiesController : ControllerBase
    {
        private readonly RealEstateDbContext _db;

        public ActivitiesController(RealEstateDbContext db) => _db = db;

        [HttpGet]
        public async Task<IActionResult> GetForEntity([FromQuery] int userId, [FromQuery] string entityType, [FromQuery] int entityId)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;

            var items = await _db.ActivityLogs.AsNoTracking()
                .Where(a => a.EntityType == entityType.ToLower() && a.EntityId == entityId)
                .OrderByDescending(a => a.CreatedAt)
                .Take(100)
                .ToListAsync();

            return Ok(items);
        }
    }

    [Route("api/comments")]
    [ApiController]
    public class CommentsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;

        public CommentsController(RealEstateDbContext db) => _db = db;

        public class CreateCommentDto
        {
            public string EntityType { get; set; } = string.Empty;
            public int EntityId { get; set; }
            public string Body { get; set; } = string.Empty;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromQuery] int userId, [FromBody] CreateCommentDto dto)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Body)) return BadRequest("Comment body is required.");

            AuditUserValidation.SetAuditUser(_db, userId);
            var comment = new Comment
            {
                EntityType = dto.EntityType.Trim().ToLowerInvariant(),
                EntityId = dto.EntityId,
                Body = dto.Body.Trim(),
                AuthorId = userId,
            };
            await _db.Comments.AddAsync(comment);
            await _db.SaveChangesAsync();
            return Ok(comment);
        }
    }

    [Route("api/master-data")]
    [ApiController]
    public class MasterDataController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IRbacService _rbac;

        public MasterDataController(RealEstateDbContext db, IRbacService rbac)
        {
            _db = db;
            _rbac = rbac;
        }

        [HttpGet("localities")]
        public async Task<IActionResult> GetLocalities([FromQuery] int userId)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;
            return Ok(await _db.Localities.AsNoTracking().Where(l => l.IsActive).OrderBy(l => l.City).ThenBy(l => l.Name).ToListAsync());
        }

        public class LocalityUpsertDto
        {
            public string Name { get; set; } = string.Empty;
            public string City { get; set; } = string.Empty;
            public string State { get; set; } = string.Empty;
            public string Pincode { get; set; } = string.Empty;
        }

        [HttpPost("localities")]
        public async Task<IActionResult> CreateLocality([FromQuery] int userId, [FromBody] LocalityUpsertDto dto)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "settings.manage");
            if (err != null) return err;
            if (dto == null || string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.City))
                return BadRequest("Locality name and city are required.");

            AuditUserValidation.SetAuditUser(_db, userId);
            var loc = new Locality
            {
                Name = dto.Name.Trim(),
                City = dto.City.Trim(),
                State = dto.State?.Trim() ?? string.Empty,
                Pincode = dto.Pincode?.Trim() ?? string.Empty,
                IsActive = true,
            };
            await _db.Localities.AddAsync(loc);
            await _db.SaveChangesAsync();
            return Ok(loc);
        }

        [HttpDelete("localities/{id:int}")]
        public async Task<IActionResult> DeleteLocality(int id, [FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequirePermissionAsync(_db, _rbac, userId, "settings.manage");
            if (err != null) return err;

            var loc = await _db.Localities.FindAsync(id);
            if (loc == null) return NotFound();
            loc.IsActive = false;
            await _db.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("lookups")]
        public async Task<IActionResult> GetLookups([FromQuery] int userId)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;

            var localities = await _db.Localities.AsNoTracking().Where(l => l.IsActive).OrderBy(l => l.City).ThenBy(l => l.Name).ToListAsync();
            var leadSources = await _db.LeadSources.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();
            var leadStatuses = await _db.LeadStatuses.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SortOrder).ToListAsync();

            return Ok(new { localities, leadSources, leadStatuses });
        }
    }
}
