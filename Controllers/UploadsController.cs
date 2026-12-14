using Microsoft.AspNetCore.Mvc;
using RealEstateCRM.DATA;
using RealEstateCRM.Helpers;

namespace RealEstateCRM.Controllers
{
    [Route("api/uploads")]
    [ApiController]
    public class UploadsController : ControllerBase
    {
        private readonly RealEstateDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<UploadsController> _logger;

        private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
        {
            "general",
            "properties",
            "docs",
            "avatars"
        };

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".pdf"
        };

        public UploadsController(RealEstateDbContext db, IWebHostEnvironment env, ILogger<UploadsController> logger)
        {
            _db = db;
            _env = env;
            _logger = logger;
        }

        [HttpPost]
        [RequestSizeLimit(26_214_400)] // 25 MB
        [RequestFormLimits(MultipartBodyLengthLimit = 26_214_400)]
        public async Task<IActionResult> Upload(
            [FromQuery] int userId,
            [FromQuery] string? folder = "general",
            IFormFile? file = null)
        {
            var err = await AuditUserValidation.ValidateAuditUserAsync(_db, userId);
            if (err != null) return err;

            if (file == null || file.Length == 0)
                return BadRequest(new { success = false, message = "A non-empty file is required." });

            if (file.Length > 25 * 1024 * 1024)
                return BadRequest(new { success = false, message = "File size must not exceed 25 MB." });

            var cleanFolder = string.IsNullOrWhiteSpace(folder) ? "general" : folder.Trim().ToLowerInvariant();
            if (!AllowedFolders.Contains(cleanFolder))
                cleanFolder = "general";

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
                return BadRequest(new { success = false, message = "Only image (.jpg, .png, .webp, .gif) and .pdf files are supported." });

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(_env.ContentRootPath, "wwwroot")
                : _env.WebRootPath;

            var targetDir = Path.Combine(webRoot, "uploads", cleanFolder);
            Directory.CreateDirectory(targetDir);

            var uniqueName = $"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
            var fullPath = Path.Combine(targetDir, uniqueName);

            await using (var stream = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await file.CopyToAsync(stream);
            }

            var publicUrl = $"/uploads/{cleanFolder}/{uniqueName}";
            _logger.LogInformation("Uploaded file {Url} ({Size} bytes) by UserId={UserId}", publicUrl, file.Length, userId);

            return Ok(new
            {
                success = true,
                url = publicUrl,
                fileName = uniqueName,
                contentType = file.ContentType,
                size = file.Length
            });
        }
    }
}
