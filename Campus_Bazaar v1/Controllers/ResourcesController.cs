using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/resources")]
    public class ResourcesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ResourcesController> _logger;

        public ResourcesController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            ILogger<ResourcesController> logger)
        {
            _context = context;
            _environment = environment;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> GetResources(
            [FromQuery] string? q = null,
            [FromQuery] string? keyword = null,
            [FromQuery] int? courseId = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                departmentCode,
                fileType,
                sortBy,
                cancellationToken);

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                items,
                "Resources retrieved successfully."
            ));
        }

        [HttpGet("search")]
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> SearchResources(
            [FromQuery] string? q = null,
            [FromQuery] string? keyword = null,
            [FromQuery] int? courseId = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                departmentCode,
                fileType,
                sortBy,
                cancellationToken);

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                items,
                "Filtered resources retrieved successfully."
            ));
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<ApiResponse<ResourceDetailDto>>> GetResourceById(
            int id,
            CancellationToken cancellationToken = default)
        {
            var resource = await _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                    .ThenInclude(c => c!.Department)
                .Include(r => r.Uploader)
                .FirstOrDefaultAsync(r => r.ResourceId == id && r.Status == "Published", cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<ResourceDetailDto>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            await TryRecordActivityAsync(id, "View", cancellationToken);
            var (views, downloads) = await TryGetActivityCountsAsync(id, cancellationToken);

            var detail = new ResourceDetailDto
            {
                ResourceId = resource.ResourceId,
                Title = resource.Title,
                Description = resource.Description,
                Course = resource.Course != null ? resource.Course.CourseName : "Unassigned",
                CourseCode = resource.Course != null ? resource.Course.CourseCode : string.Empty,
                DepartmentCode = resource.Course?.Department != null ? resource.Course.Department.DepartmentCode : string.Empty,
                FileType = resource.FileType,
                FileSize = resource.FileSize,
                UploaderName = resource.Uploader != null ? resource.Uploader.FullName : "Unknown",
                UploadedByUserId = resource.UploadedByUserId,
                Status = resource.Status,
                UploadDate = resource.CreatedAt,
                ViewCount = views,
                DownloadCount = downloads
            };

            return Ok(ApiResponse<ResourceDetailDto>.SuccessResult(
                detail,
                "Resource details retrieved successfully."
            ));
        }

        [HttpGet("{id:int}/download")]
        public async Task<IActionResult> DownloadResource(
            int id,
            CancellationToken cancellationToken = default)
        {
            var resource = await _context.Resources
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.ResourceId == id && r.Status == "Published", cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            var fullPath = ResolvePhysicalFilePath(resource.StorageKey);
            if (string.IsNullOrWhiteSpace(fullPath) || !System.IO.File.Exists(fullPath))
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    "The requested resource file could not be located on the server."
                ));
            }

            await TryRecordActivityAsync(id, "Download", cancellationToken);

            var downloadFileName = BuildSafeDownloadFileName(resource.Title, resource.FileType, fullPath);
            var contentType = ResolveContentType(downloadFileName, resource.FileType);

            return PhysicalFile(fullPath, contentType, downloadFileName, enableRangeProcessing: true);
        }

        [HttpDelete("{id:int}")]
        public async Task<ActionResult<ApiResponse<object>>> DeleteResource(
            int id,
            CancellationToken cancellationToken = default)
        {
            var (currentUserId, currentUserRole) = GetCallerIdentity();
            if (!currentUserId.HasValue && !string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                return Unauthorized(ApiResponse<object>.FailureResult(
                    "Authentication is required to delete a resource."
                ));
            }

            var resource = await _context.Resources
                .FirstOrDefaultAsync(r => r.ResourceId == id, cancellationToken);

            if (resource == null)
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            var isAdmin = string.Equals(currentUserRole, "Admin", StringComparison.OrdinalIgnoreCase);
            var isOwner = currentUserId.HasValue && resource.UploadedByUserId == currentUserId.Value;

            if (!isAdmin && !isOwner)
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.FailureResult(
                    "You do not have permission to delete this resource."
                ));
            }

            var physicalPath = ResolvePhysicalFilePath(resource.StorageKey);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                _context.Resources.Remove(resource);
                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync(cancellationToken);
                _logger.LogError(ex, "Failed to delete database record for ResourceId {ResourceId}.", id);
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<object>.FailureResult(
                    "Failed to delete the resource record."
                ));
            }

            if (!string.IsNullOrWhiteSpace(physicalPath) && System.IO.File.Exists(physicalPath))
            {
                try
                {
                    System.IO.File.Delete(physicalPath);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Database record deleted for ResourceId {ResourceId}, but physical file cleanup failed at {Path}.", id, physicalPath);
                }
            }

            return Ok(ApiResponse<object>.SuccessResult(
                new { ResourceId = id },
                "Resource deleted successfully."
            ));
        }

        private async Task<List<ResourceResponseDto>> QueryPublishedResourcesAsync(
            string? searchTerm,
            int? courseId,
            string? departmentCode,
            string? fileType,
            string? sortBy,
            CancellationToken cancellationToken)
        {
            IQueryable<Resource> query = _context.Resources
                .AsNoTracking()
                .Where(r => r.Status == "Published");

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim();
                query = query.Where(r =>
                    r.Title.Contains(term) ||
                    (r.Description != null && r.Description.Contains(term)) ||
                    (r.Course != null && (r.Course.CourseName.Contains(term) || r.Course.CourseCode.Contains(term))));
            }

            if (courseId.HasValue && courseId.Value > 0)
            {
                query = query.Where(r => r.CourseId == courseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var dept = departmentCode.Trim();
                query = query.Where(r =>
                    r.Course != null &&
                    r.Course.Department != null &&
                    r.Course.Department.DepartmentCode == dept);
            }

            if (!string.IsNullOrWhiteSpace(fileType))
            {
                var type = fileType.Trim();
                query = query.Where(r => r.FileType == type);
            }

            query = (sortBy ?? "newest").Trim().ToLowerInvariant() switch
            {
                "oldest" => query.OrderBy(r => r.CreatedAt),
                "title" => query.OrderBy(r => r.Title),
                _ => query.OrderByDescending(r => r.CreatedAt)
            };

            return await query
                .Select(r => new ResourceResponseDto
                {
                    ResourceId = r.ResourceId,
                    Title = r.Title,
                    Course = r.Course != null ? r.Course.CourseName : "Unassigned",
                    FileType = r.FileType,
                    UploadDate = r.CreatedAt
                })
                .ToListAsync(cancellationToken);
        }

        private (int? UserId, string? Role) GetCallerIdentity()
        {
            int? userId = null;
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (int.TryParse(userIdClaim, out var parsedClaimId))
            {
                userId = parsedClaimId;
            }
            else if (Request.Headers.TryGetValue("X-User-Id", out var headerUserId) &&
                     int.TryParse(headerUserId.FirstOrDefault(), out var parsedHeaderId))
            {
                userId = parsedHeaderId;
            }

            var role = User.FindFirstValue(ClaimTypes.Role)
                ?? (Request.Headers.TryGetValue("X-User-Role", out var headerRole) ? headerRole.FirstOrDefault() : null);

            return (userId, role);
        }

        private string? ResolvePhysicalFilePath(string storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                return null;
            }

            var sanitizedRelative = storageKey
                .Trim()
                .TrimStart('/', '\\')
                .Replace('/', Path.DirectorySeparatorChar)
                .Replace('\\', Path.DirectorySeparatorChar);

            var storageRoot = _configuration["Storage:RootPath"] ?? Path.Combine("Storage", "Resources");
            var baseDirectory = Path.IsPathRooted(storageRoot)
                ? Path.GetFullPath(storageRoot)
                : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, storageRoot));

            var candidatePath = Path.IsPathRooted(storageKey)
                ? Path.GetFullPath(storageKey)
                : Path.GetFullPath(Path.Combine(baseDirectory, sanitizedRelative));

            // Fallback check relative to ContentRootPath if StorageKey already includes "Storage/Resources/..."
            if (!System.IO.File.Exists(candidatePath) && !Path.IsPathRooted(storageKey))
            {
                var contentRootCandidate = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, sanitizedRelative));
                if (System.IO.File.Exists(contentRootCandidate))
                {
                    candidatePath = contentRootCandidate;
                }
            }

            // Prevent directory traversal outside ContentRootPath / baseDirectory
            var contentRootFull = Path.GetFullPath(_environment.ContentRootPath);
            if (!candidatePath.StartsWith(baseDirectory, StringComparison.OrdinalIgnoreCase) &&
                !candidatePath.StartsWith(contentRootFull, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return candidatePath;
        }

        private static string BuildSafeDownloadFileName(string title, string fileType, string fullPath)
        {
            var extension = Path.GetExtension(fullPath);
            if (string.IsNullOrWhiteSpace(extension) && !string.IsNullOrWhiteSpace(fileType))
            {
                extension = "." + fileType.Trim().TrimStart('.').ToLowerInvariant();
            }

            var safeBaseName = string.IsNullOrWhiteSpace(title) ? "resource" : title.Trim();
            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                safeBaseName = safeBaseName.Replace(invalidChar, '_');
            }

            if (!string.IsNullOrWhiteSpace(extension) &&
                !safeBaseName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                safeBaseName += extension;
            }

            return safeBaseName;
        }

        private static string ResolveContentType(string fileName, string fileType)
        {
            var provider = new FileExtensionContentTypeProvider();
            if (provider.TryGetContentType(fileName, out var contentType))
            {
                return contentType;
            }

            return (fileType ?? string.Empty).Trim().ToUpperInvariant() switch
            {
                "PDF" => "application/pdf",
                "DOCX" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "PPTX" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                "TXT" => "text/plain",
                _ => "application/octet-stream"
            };
        }

        private async Task TryRecordActivityAsync(int resourceId, string activityType, CancellationToken cancellationToken)
        {
            try
            {
                var (userId, _) = GetCallerIdentity();
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO ResourceActivities (ResourceId, UserId, ActivityType, CreatedAt) VALUES ({resourceId}, {userId}, {activityType}, {DateTime.UtcNow})",
                    cancellationToken);
            }
            catch
            {
                // Safely ignored until Member 3 finalizes the ResourceActivities table/columns
            }
        }

        private async Task<(int Views, int Downloads)> TryGetActivityCountsAsync(int resourceId, CancellationToken cancellationToken)
        {
            try
            {
                var views = await _context.Database
                    .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM ResourceActivities WHERE ResourceId = {resourceId} AND ActivityType = 'View'")
                    .FirstOrDefaultAsync(cancellationToken);

                var downloads = await _context.Database
                    .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM ResourceActivities WHERE ResourceId = {resourceId} AND ActivityType = 'Download'")
                    .FirstOrDefaultAsync(cancellationToken);

                return (views, downloads);
            }
            catch
            {
                return (0, 0);
            }
        }
    }
}