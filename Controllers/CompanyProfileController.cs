using Microsoft.AspNetCore.Mvc;
using RealEstateCRM.DATA;
using RealEstateCRM.DTO;
using RealEstateCRM.Helpers;
using RealEstateCRM.Services;

namespace RealEstateCRM.Controllers
{
    [Route("api/company-profile")]
    [ApiController]
    public class CompanyProfileController : ControllerBase
    {
        private readonly RealEstateDbContext _context;
        private readonly ICompanyProfileService _service;
        private readonly IRbacService _rbac;

        public CompanyProfileController(RealEstateDbContext context, ICompanyProfileService service, IRbacService rbac)
        {
            _context = context;
            _service = service;
            _rbac = rbac;
        }

        [HttpGet("branding")]
        public async Task<IActionResult> GetBranding() => Ok(await _service.GetBrandingAsync());

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int userId)
        {
            var err = await RbacAuthorization.RequireAnyPermissionAsync(_context, _rbac, userId, "settings.view", "settings.manage", "deals.view");
            if (err != null) return err;
            return Ok(await _service.GetAsync());
        }

        [HttpPut]
        public async Task<IActionResult> Update([FromQuery] int userId, [FromBody] CompanyProfileUpsertDto dto)
        {
            if (dto == null) return BadRequest();
            var err = await RbacAuthorization.RequirePermissionAsync(_context, _rbac, userId, "settings.manage");
            if (err != null) return err;

            AuditUserValidation.SetAuditUser(_context, userId);
            return Ok(await _service.UpdateAsync(dto));
        }
    }
}
