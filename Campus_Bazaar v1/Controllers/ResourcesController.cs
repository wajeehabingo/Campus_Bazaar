using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Campus_Bazaar_v1.Services;
using CampusBazaar.DSA.Algorithms;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/resources")]
    public partial class ResourcesController : ControllerBase
    {
        private const long MaxFileSizeBytes = 1048576; // 1 MB = 1024 * 1024 bytes
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf",
            ".docx",
            ".pptx"
        };
        private static readonly object DownloadCountsLock = new();
        private static readonly object DiscoverySyncLock = new();
        private static bool _discoveryIndexInitialized = false;

        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ResourcesController> _logger;
        private readonly ResourceDiscoveryService _discoveryService;
        private readonly ActivityTracker _activityTracker;
        private readonly PythonAnalyticsService _analyticsService;

        public ResourcesController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            ILogger<ResourcesController> logger,
            ResourceDiscoveryService discoveryService,
            ActivityTracker activityTracker,
            PythonAnalyticsService analyticsService)
        {
            _context = context;
            _environment = environment;
            _configuration = configuration;
            _logger = logger;
            _discoveryService = discoveryService;
            _activityTracker = activityTracker;
            _analyticsService = analyticsService;
        }

        [HttpGet]
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> GetResources(
            [FromQuery] string? q = null,
            [FromQuery] string? keyword = null,
            [FromQuery] int? courseId = null,
            [FromQuery] string? courseCode = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? department = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? category = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                courseCode,
                departmentCode ?? department,
                fileType,
                category,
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
            [FromQuery] string? courseCode = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? department = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? category = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var searchTerm = !string.IsNullOrWhiteSpace(q) ? q.Trim() : keyword?.Trim();
            var items = await QueryPublishedResourcesAsync(
                searchTerm,
                courseId,
                courseCode,
                departmentCode ?? department,
                fileType,
                category,
                sortBy,
                cancellationToken);

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                items,
                "Filtered resources retrieved successfully."
            ));
        }

        [HttpGet("dsa/prefix")]
        public async Task<ActionResult<ApiResponse<List<ResourceItem>>>> SearchByPrefix(
            [FromQuery] string prefix,
            CancellationToken cancellationToken = default)
        {
            await EnsureDiscoveryIndexAsync(cancellationToken);
            var matches = _discoveryService.SearchByTitlePrefix(prefix ?? string.Empty);
            return Ok(ApiResponse<List<ResourceItem>>.SuccessResult(
                matches,
                "Prefix search completed."
            ));
        }

        [HttpGet("dsa/top-downloads")]
        public async Task<ActionResult<ApiResponse<List<ResourceItem>>>> GetTopDownloadsByHeap(
            [FromQuery] int k = 5,
            CancellationToken cancellationToken = default)
        {
            await EnsureDiscoveryIndexAsync(cancellationToken);

            var persistedCounts = LoadPersistedDownloadCounts();
            var publishedResources = await _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                .Include(r => r.Uploader)
                .Where(r => r.Status == "Published")
                .ToListAsync(cancellationToken);

            var candidateItems = new List<ResourceItem>(publishedResources.Count);
            foreach (var res in publishedResources)
            {
                var existing = _discoveryService.GetById(res.ResourceId);
                var item = existing ?? ToDsaResourceItem(res);
                if (persistedCounts.TryGetValue(res.ResourceId, out var savedDownloads))
                {
                    item.DownloadCount = Math.Max(item.DownloadCount, savedDownloads);
                }
                _discoveryService.AddResource(item);
                candidateItems.Add(item);
            }

            var top = _discoveryService.GetTopDownloaded(candidateItems, k)
                .Where(item => item != null)
                .OrderByDescending(item => item.DownloadCount)
                .ThenBy(item => item.Id)
                .Take(Math.Max(1, k))
                .ToList();

            return Ok(ApiResponse<List<ResourceItem>>.SuccessResult(
                top,
                "Top downloaded items retrieved."
            ));
        }

        [HttpGet("dsa/recent-views")]
        [Authorize]
        public ActionResult<ApiResponse<List<ResourceItem>>> GetRecentViews()
        {
            var caller = GetCallerIdentity();
            if (caller.UserId is not > 0)
            {
                return Unauthorized(ApiResponse<object>.FailureResult("A valid user identity is required."));
            }

            return Ok(ApiResponse<List<ResourceItem>>.SuccessResult(
                _activityTracker.GetRecentViewsForUser(caller.UserId.Value),
                "Recent views retrieved."
            ));
        }

        [HttpPost("dsa/undo-action")]
        [Authorize]
        public ActionResult<ApiResponse<object>> UndoLastAction()
        {
            var caller = GetCallerIdentity();
            if (caller.UserId is not > 0)
            {
                return Unauthorized(ApiResponse<object>.FailureResult("A valid user identity is required."));
            }

            var undone = _activityTracker.UndoLastActionForUser(caller.UserId.Value);
            return Ok(ApiResponse<object>.SuccessResult(
                new { undoneAction = undone, remainingActions = _activityTracker.GetActionCountForUser(caller.UserId.Value) },
                undone != null ? "Last action undone." : "No actions to undo."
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

            await EnsureDiscoveryIndexAsync(cancellationToken);

            var caller = GetCallerIdentity();
            var (dbViews, dbDownloads) = await IncrementViewAndReadCountersAsync(id, caller.UserId, cancellationToken);
            var persistedCounts = LoadPersistedDownloadCounts();
            persistedCounts.TryGetValue(id, out var downloads);

            var existingDsa = _discoveryService.GetById(id);
            var effectiveDownloads = Math.Max(
                dbDownloads,
                existingDsa != null ? Math.Max(existingDsa.DownloadCount, downloads) : downloads);
            var dsaItem = existingDsa ?? ToDsaResourceItem(resource, downloadCount: effectiveDownloads);
            dsaItem.DownloadCount = effectiveDownloads;
            _discoveryService.AddResource(dsaItem);
            if (caller.UserId is > 0)
            {
                _activityTracker.RecordViewForUser(caller.UserId.Value, dsaItem);
                _activityTracker.RecordActionForUser(caller.UserId.Value, $"Viewed #{id}: {resource.Title}");
            }

            var resolvedDepartmentCode = !string.IsNullOrWhiteSpace(resource.Course?.Department?.DepartmentCode)
                ? DepartmentCodeHelper.NormalizeCode(resource.Course.Department.DepartmentCode)
                : DepartmentCodeHelper.NormalizeCode(ExtractFieldFromDescription(resource.Description, "Department:"));

            var detail = new ResourceDetailDto
            {
                ResourceId = resource.ResourceId,
                Title = resource.Title,
                Description = resource.Description,
                Course = resource.Course != null ? resource.Course.CourseName : "Unassigned",
                CourseCode = resource.Course != null ? resource.Course.CourseCode : string.Empty,
                DepartmentCode = resolvedDepartmentCode,
                FileType = resource.FileType,
                FileSize = resource.FileSize,
                UploaderName = resource.Uploader != null ? resource.Uploader.FullName : "Unknown",
                UploadedByUserId = resource.UploadedByUserId,
                Status = resource.Status,
                UploadDate = resource.CreatedAt,
                ViewCount = dbViews,
                DownloadCount = effectiveDownloads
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

            var fullPath = ResolveExistingPhysicalFilePath(resource.StorageKey);
            if (string.IsNullOrWhiteSpace(fullPath) || !System.IO.File.Exists(fullPath))
            {
                _logger.LogWarning("Stored file is missing for resource {ResourceId}.", id);
                return NotFound(ApiResponse<object>.FailureResult(
                    "The stored file for this resource is unavailable."
                ));
            }

            await EnsureDiscoveryIndexAsync(cancellationToken);

            var caller = GetCallerIdentity();
            var dbDownloadCount = await RecordDownloadActivityAsync(id, caller.UserId, cancellationToken);

            var persistedCount = IncrementPersistedDownloadCount(id);
            var effectiveDownloads = Math.Max(dbDownloadCount, persistedCount);
            var dsaItem = _discoveryService.GetById(id) ?? ToDsaResourceItem(resource);
            dsaItem.DownloadCount = effectiveDownloads > 0 ? effectiveDownloads : dsaItem.DownloadCount + 1;
            _discoveryService.AddResource(dsaItem);
            if (caller.UserId is > 0)
            {
                _activityTracker.RecordActionForUser(caller.UserId.Value, $"Downloaded #{id}: {resource.Title}");
            }

            var downloadFileName = BuildSafeDownloadFileName(resource.Title, resource.FileType, fullPath);
            var contentType = ResolveContentType(downloadFileName, resource.FileType);

            return PhysicalFile(fullPath, contentType, downloadFileName, enableRangeProcessing: true);
        }

        [HttpPost("upload")]
        [Authorize]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxFileSizeBytes)]
        public async Task<ActionResult<ApiResponse<ResourceDetailDto>>> UploadResource(
            [FromForm] UploadResourceDto request,
            CancellationToken cancellationToken = default)
        {
            var errors = new List<string>();

            if (request.File == null || request.File.Length <= 0)
            {
                errors.Add("A non-empty file is required.");
            }
            else if (request.File.Length > MaxFileSizeBytes)
            {
                errors.Add($"File size exceeds the maximum allowed limit of {MaxFileSizeBytes} bytes (1 MB).");
            }

            if (string.IsNullOrWhiteSpace(request.Title))
            {
                errors.Add("Title is required.");
            }
            else if (request.Title.Trim().Length > 200)
            {
                errors.Add("Title cannot exceed 200 characters.");
            }

            var formCourseCode = Request.HasFormContentType
                ? (Request.Form["courseCode"].FirstOrDefault() ?? string.Empty).Trim()
                : string.Empty;

            if (string.IsNullOrWhiteSpace(formCourseCode) && request.CourseId <= 0)
            {
                errors.Add("Course code or course ID is required.");
            }

            var rawExtension = request.File != null ? Path.GetExtension(request.File.FileName) : string.Empty;
            if (string.IsNullOrWhiteSpace(rawExtension) || !AllowedExtensions.Contains(rawExtension))
            {
                errors.Add("Unsupported file type. Only .pdf, .docx, and .pptx files are allowed.");
            }

            if (errors.Count > 0)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    errors
                ));
            }

            var courseQuery = _context.Courses
                .AsNoTracking()
                .Include(c => c.Department);
            var course = !string.IsNullOrWhiteSpace(formCourseCode)
                ? await courseQuery.FirstOrDefaultAsync(
                    c => c.CourseCode == formCourseCode.Trim(),
                    cancellationToken)
                : await courseQuery.FirstOrDefaultAsync(
                    c => c.CourseId == request.CourseId,
                    cancellationToken);

            if (course == null)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { $"Invalid course '{formCourseCode}' (CourseId: {request.CourseId}). The specified course does not exist." }
                ));
            }
            if (!string.IsNullOrWhiteSpace(formCourseCode) && request.CourseId > 0 && request.CourseId != course.CourseId)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "The submitted course code and course ID refer to different courses." }
                ));
            }

            var (callerUserId, _) = GetCallerIdentity();
            if (!callerUserId.HasValue)
            {
                return Unauthorized(ApiResponse<ResourceDetailDto>.FailureResult(
                    "A valid student login is required to upload resources."
                ));
            }

            var uploaderId = callerUserId.Value;
            var uploader = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == uploaderId)
                .Select(u => new { u.AccountStatus, u.Role, u.FullName })
                .FirstOrDefaultAsync(cancellationToken);
            if (uploader == null || uploader.AccountStatus != "Active" || uploader.Role != "Student")
            {
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Only active student accounts can upload resources."
                ));
            }

            var actualDepartmentCode = DepartmentCodeHelper.NormalizeCode(course.Department?.DepartmentCode);
            if (!string.IsNullOrWhiteSpace(request.Department) &&
                !string.Equals(DepartmentCodeHelper.NormalizeCode(request.Department), actualDepartmentCode, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "The selected department does not match the selected course." }
                ));
            }

            byte[] fileBytes;
            await using (var memoryStream = new MemoryStream())
            {
                await request.File!.CopyToAsync(memoryStream, cancellationToken);
                fileBytes = memoryStream.ToArray();
            }

            if (fileBytes.Length == 0 || fileBytes.Length > MaxFileSizeBytes)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "Uploaded file is empty or exceeds 1048576 bytes (1 MB)." }
                ));
            }

            if (!IsValidDocumentContent(fileBytes, rawExtension, out var contentValidationError))
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { contentValidationError ?? "Uploaded file content failed document validation." }
                ));
            }

            var sha256Hash = ComputeSha256Hex(fileBytes);
            var existingDuplicate = await _context.Resources
                .AsNoTracking()
                .Where(r => r.FileHash == sha256Hash && r.Status == "Published")
                .Select(r => new { r.ResourceId, r.Title })
                .FirstOrDefaultAsync(cancellationToken);

            if (existingDuplicate != null)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Duplicate resource detected.",
                    new List<string> { $"An identical file already exists (Resource #{existingDuplicate.ResourceId}: {existingDuplicate.Title})." }
                ));
            }

            var moderationText = string.Join("\n", new[] { request.Title, request.Description, request.Keywords }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
            if (moderationText.Length > 5000)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "The combined title, description, and keywords cannot exceed 5000 characters." }
                ));
            }

            var moderation = await _analyticsService.ModerateMessageAsync(moderationText, cancellationToken);
            if (!moderation.ServiceAvailable)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource moderation is temporarily unavailable. The resource was not saved. Please try again later."
                ));
            }

            if (!moderation.IsAppropriate || moderation.IsSpam)
            {
                return UnprocessableEntity(ApiResponse<ResourceDetailDto>.FailureResult(
                    "The resource was blocked by content moderation.",
                    new List<string> { moderation.FlagReason ?? moderation.ClassificationLabel }
                ));
            }

            var normalizedExt = rawExtension.ToLowerInvariant();
            var relativeStorageKey = $"uploads/resources/{Guid.NewGuid():N}{normalizedExt}";
            var physicalFilePath = ResolveWritePhysicalFilePath(relativeStorageKey);

            if (string.IsNullOrWhiteSpace(physicalFilePath))
            {
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Unable to resolve target storage path."
                ));
            }

            try
            {
                var directoryPath = Path.GetDirectoryName(physicalFilePath);
                if (!string.IsNullOrWhiteSpace(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                await System.IO.File.WriteAllBytesAsync(physicalFilePath, fileBytes, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                TryDeleteUploadedFile(physicalFilePath);
                throw;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var fileRemoved = TryDeleteUploadedFile(physicalFilePath);
                _logger.LogError(ex, "Failed to store uploaded resource file.");
                var message = fileRemoved
                    ? "The uploaded file could not be stored. Please try again."
                    : "The uploaded file could not be stored, and its partial file could not be removed. Contact support.";
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(message));
            }

            var combinedDescription = BuildCombinedDescription(
                request.Description,
                request.Keywords,
                request.Department,
                request.Category);
            var fileTypeLabel = normalizedExt.TrimStart('.').ToUpperInvariant();

            var entity = new Resource
            {
                Title = request.Title.Trim(),
                Description = combinedDescription,
                StorageKey = relativeStorageKey,
                FileType = fileTypeLabel,
                FileSize = fileBytes.LongLength,
                FileHash = sha256Hash,
                CourseId = course.CourseId,
                UploadedByUserId = uploaderId,
                Status = "Published",
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                _context.Resources.Add(entity);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex)
            {
                var fileRemoved = TryDeleteUploadedFile(physicalFilePath);
                _logger.LogError(ex, "Failed to save uploaded resource metadata to database.");
                var message = fileRemoved
                    ? "Failed to save resource metadata to the database. Please try again."
                    : "Failed to save resource metadata, and the uploaded file could not be removed. Contact support.";
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(message));
            }

            var uploaderName = uploader.FullName;

            _discoveryService.AddResource(ToDsaResourceItem(
                entity,
                courseCode: course.CourseCode,
                uploaderName: uploaderName,
                downloadCount: 0));
            _activityTracker.RecordActionForUser(uploaderId, $"Uploaded #{entity.ResourceId}: {entity.Title}");

            var dto = new ResourceDetailDto
            {
                ResourceId = entity.ResourceId,
                Title = entity.Title,
                Description = entity.Description,
                Course = course.CourseName,
                CourseCode = course.CourseCode,
                DepartmentCode = actualDepartmentCode ?? string.Empty,
                FileType = entity.FileType,
                FileSize = entity.FileSize,
                UploaderName = uploaderName,
                UploadedByUserId = entity.UploadedByUserId,
                Status = entity.Status,
                UploadDate = entity.CreatedAt,
                ViewCount = 0,
                DownloadCount = 0
            };

            return CreatedAtAction(
                nameof(GetResourceById),
                new { id = entity.ResourceId },
                ApiResponse<ResourceDetailDto>.SuccessResult(dto, "Resource uploaded successfully.")
            );
        }

        [HttpPost("check-duplicate")]
        [Authorize]
        public async Task<IActionResult> CheckDuplicate(
            [FromBody] DuplicateCheckRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || (string.IsNullOrWhiteSpace(request.Text) && string.IsNullOrWhiteSpace(request.FileName)))
            {
                return BadRequest(ApiResponse<object>.FailureResult("Text or filename is required."));
            }

            try
            {
                var result = await _analyticsService.CheckDuplicateAsync(request, cancellationToken);
                return Ok(result);
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "ML duplicate-check service is unavailable.");
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult(
                    "Semantic duplicate checking is temporarily unavailable."));
            }
        }

        [HttpPost("analyze-upload")]
        [Authorize]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxFileSizeBytes)]
        public async Task<IActionResult> AnalyzeUpload(
            [FromForm] IFormFile? file,
            [FromForm] string? title = "",
            [FromForm] string? department = "",
            [FromForm] string? category = "",
            CancellationToken cancellationToken = default)
        {
            if (file == null || file.Length <= 0 || file.Length > MaxFileSizeBytes)
            {
                return BadRequest(ApiResponse<object>.FailureResult("A non-empty file under 1 MB is required."));
            }

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            {
                return BadRequest(ApiResponse<object>.FailureResult("Unsupported file type."));
            }

            byte[] fileBytes;
            await using (var ms = new MemoryStream())
            {
                await file.CopyToAsync(ms, cancellationToken);
                fileBytes = ms.ToArray();
            }

            var analysis = await _analyticsService.AnalyzeUploadAsync(
                fileBytes,
                Path.GetFileName(file.FileName),
                title,
                department,
                category,
                cancellationToken);
            if (!analysis.HasValue)
            {
                return StatusCode(StatusCodes.Status503ServiceUnavailable, ApiResponse<object>.FailureResult(
                    "AI indexing service is temporarily unavailable."));
            }

            return Ok(analysis.Value);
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

            var physicalPath = ResolveExistingPhysicalFilePath(resource.StorageKey);

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                await DeleteDependentResourceRowsAsync(id, cancellationToken);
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

            _discoveryService.RemoveResource(id);
            RemovePersistedDownloadCount(id);
            if (currentUserId is > 0)
            {
                _activityTracker.RecordActionForUser(currentUserId.Value, $"Deleted #{id}: {resource.Title}");
            }

            return Ok(ApiResponse<object>.SuccessResult(
                new { ResourceId = id },
                "Resource deleted successfully."
            ));
        }

        private async Task<List<ResourceResponseDto>> QueryPublishedResourcesAsync(
            string? searchTerm,
            int? courseId,
            string? courseCode,
            string? departmentCode,
            string? fileType,
            string? category,
            string? sortBy,
            CancellationToken cancellationToken)
        {
            var query = _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                    .ThenInclude(c => c!.Department)
                .Include(r => r.Uploader)
                .Where(r => r.Status == "Published");

            if (courseId.HasValue && courseId.Value > 0)
            {
                query = query.Where(r => r.CourseId == courseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(courseCode))
            {
                var normalizedCourseCode = courseCode.Trim().ToUpperInvariant().Replace("-", string.Empty);
                query = query.Where(r => r.Course != null &&
                    r.Course.CourseCode.ToUpper().Replace("-", string.Empty) == normalizedCourseCode);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var deptNorm = DepartmentCodeHelper.NormalizeCode(departmentCode);
                if (deptNorm == "APC")
                {
                    query = query.Where(r =>
                        (r.Course != null && r.Course.Department != null &&
                         (r.Course.Department.DepartmentCode.ToUpper() == "APC" ||
                          r.Course.Department.DepartmentCode.ToUpper() == "AC" ||
                          r.Course.Department.DepartmentCode.ToUpper() == "ACP")) ||
                        (!string.IsNullOrEmpty(r.Description) &&
                         (r.Description.ToUpper().Contains("DEPARTMENT: APC") ||
                          r.Description.ToUpper().Contains("DEPARTMENT: AC") ||
                          r.Description.ToUpper().Contains("DEPARTMENT: ACP"))));
                }
                else
                {
                    query = query.Where(r =>
                        (r.Course != null && r.Course.Department != null && r.Course.Department.DepartmentCode.ToUpper() == deptNorm) ||
                        (!string.IsNullOrEmpty(r.Description) && r.Description.ToUpper().Contains("DEPARTMENT: " + deptNorm)));
                }
            }

            if (!string.IsNullOrWhiteSpace(fileType))
            {
                var extClean = fileType.Trim().TrimStart('.').ToUpperInvariant();
                query = query.Where(r => r.FileType.ToUpper() == extClean);
            }

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var termLower = searchTerm.ToLowerInvariant();
                query = query.Where(r =>
                    r.Title.ToLower().Contains(termLower) ||
                    (!string.IsNullOrEmpty(r.Description) && r.Description.ToLower().Contains(termLower)) ||
                    (r.Course != null && (r.Course.CourseCode.ToLower().Contains(termLower) || r.Course.CourseName.ToLower().Contains(termLower))));
            }

            var resources = await query.ToListAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(category))
            {
                resources = resources
                    .Where(r => string.Equals(
                        ExtractFieldFromDescription(r.Description, "Category:"),
                        category.Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var downloadCounts = LoadPersistedDownloadCounts();

            var ordered = (sortBy?.Trim().ToLowerInvariant()) switch
            {
                "oldest" => resources.OrderBy(r => r.CreatedAt).ToList(),
                "title" => resources.OrderBy(r => r.Title, StringComparer.OrdinalIgnoreCase).ToList(),
                "downloads" => resources
                    .OrderByDescending(r => downloadCounts.TryGetValue(r.ResourceId, out var c) ? c : 0)
                    .ThenByDescending(r => r.CreatedAt)
                    .ToList(),
                _ => resources.OrderByDescending(r => r.CreatedAt).ToList()
            };

            return ordered.Select(r => new ResourceResponseDto
            {
                ResourceId = r.ResourceId,
                Title = r.Title,
                Course = r.Course != null ? r.Course.CourseName : "Unassigned",
                CourseCode = r.Course?.CourseCode ?? string.Empty,
                DepartmentCode = r.Course?.Department?.DepartmentCode
                    ?? ExtractFieldFromDescription(r.Description, "Department:"),
                Category = ExtractFieldFromDescription(r.Description, "Category:"),
                Description = r.Description ?? string.Empty,
                Keywords = ExtractFieldFromDescription(r.Description, "Keywords:"),
                FileSize = r.FileSize,
                UploaderName = r.Uploader?.FullName ?? "Unknown",
                FileType = r.FileType,
                UploadDate = r.CreatedAt
            }).ToList();
        }

        private async Task EnsureDiscoveryIndexAsync(CancellationToken cancellationToken)
        {
            if (_discoveryIndexInitialized)
            {
                return;
            }

            var items = await _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                .Include(r => r.Uploader)
                .Where(r => r.Status == "Published")
                .ToListAsync(cancellationToken);

            var counts = LoadPersistedDownloadCounts();

            lock (DiscoverySyncLock)
            {
                if (_discoveryIndexInitialized)
                {
                    return;
                }

                foreach (var res in items)
                {
                    counts.TryGetValue(res.ResourceId, out var dl);
                    _discoveryService.AddResource(ToDsaResourceItem(res, downloadCount: dl));
                }

                _discoveryIndexInitialized = true;
            }
        }

        private static ResourceItem ToDsaResourceItem(
            Resource resource,
            string? courseCode = null,
            string? uploaderName = null,
            int downloadCount = 0)
        {
            var resolvedCourseCode = !string.IsNullOrWhiteSpace(courseCode)
                ? courseCode
                : (resource.Course?.CourseCode ?? string.Empty);
            var resolvedUploaderName = !string.IsNullOrWhiteSpace(uploaderName)
                ? uploaderName
                : (resource.Uploader?.FullName ?? "Unknown");

            return new ResourceItem(
                resource.ResourceId,
                resource.Title ?? string.Empty,
                resolvedCourseCode,
                resource.FileType ?? string.Empty,
                resolvedUploaderName,
                resource.StorageKey ?? string.Empty)
            {
                DownloadCount = downloadCount
            };
        }

        private string GetDownloadCountsFilePath()
        {
            var customPath = _configuration["Storage:DownloadCountsPath"];
            if (!string.IsNullOrWhiteSpace(customPath))
            {
                return Path.GetFullPath(customPath);
            }

            return Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "App_Data", "download-counts.json"));
        }

        private Dictionary<int, int> LoadPersistedDownloadCounts()
        {
            lock (DownloadCountsLock)
            {
                try
                {
                    var path = GetDownloadCountsFilePath();
                    if (!System.IO.File.Exists(path))
                    {
                        return new Dictionary<int, int>();
                    }

                    var json = System.IO.File.ReadAllText(path);
                    return JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new Dictionary<int, int>();
                }
                catch
                {
                    return new Dictionary<int, int>();
                }
            }
        }
        private void RemovePersistedDownloadCount(int resourceId)
        {
            lock (DownloadCountsLock)
            {
                try
                {
                    var path = GetDownloadCountsFilePath();
                    if (!System.IO.File.Exists(path))
                    {
                        return;
                    }

                    var existingJson = System.IO.File.ReadAllText(path);
                    var counts = JsonSerializer.Deserialize<Dictionary<int, int>>(existingJson);
                    if (counts != null && counts.Remove(resourceId))
                    {
                        var updatedJson = JsonSerializer.Serialize(counts, new JsonSerializerOptions { WriteIndented = true });
                        System.IO.File.WriteAllText(path, updatedJson);
                    }
                }
                catch
                {
                    // Ignore count cleanup errors
                }
            }
        }

        private int IncrementPersistedDownloadCount(int resourceId)
        {
            lock (DownloadCountsLock)
            {
                try
                {
                    var path = GetDownloadCountsFilePath();
                    var dir = Path.GetDirectoryName(path);
                    if (!string.IsNullOrWhiteSpace(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    var counts = new Dictionary<int, int>();
                    if (System.IO.File.Exists(path))
                    {
                        var existingJson = System.IO.File.ReadAllText(path);
                        counts = JsonSerializer.Deserialize<Dictionary<int, int>>(existingJson) ?? new Dictionary<int, int>();
                    }

                    counts.TryGetValue(resourceId, out var current);
                    var next = current + 1;
                    counts[resourceId] = next;

                    var updatedJson = JsonSerializer.Serialize(counts, new JsonSerializerOptions { WriteIndented = true });
                    System.IO.File.WriteAllText(path, updatedJson);
                    return next;
                }
                catch
                {
                    return 1;
                }
            }
        }

        private async Task<(int ViewCount, int DownloadCount)> IncrementViewAndReadCountersAsync(
            int resourceId,
            int? userId,
            CancellationToken cancellationToken)
        {
            const string viewColsSql = "SELECT CASE WHEN COL_LENGTH(N'dbo.Resources', N'ViewCount') IS NOT NULL AND COL_LENGTH(N'dbo.Resources', N'DownloadCount') IS NOT NULL THEN 1 ELSE 0 END AS [Value];";
            var hasCounters = await _context.Database.SqlQueryRaw<int>(viewColsSql).SingleAsync(cancellationToken) == 1;

            var views = 0;
            var downloads = 0;
            if (hasCounters)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE dbo.Resources SET ViewCount = ViewCount + 1 WHERE ResourceId = {resourceId};",
                    cancellationToken);

                var connection = _context.Database.GetDbConnection();
                var shouldClose = connection.State != System.Data.ConnectionState.Open;
                if (shouldClose) await connection.OpenAsync(cancellationToken);
                try
                {
                    await using var cmd = connection.CreateCommand();
                    cmd.CommandText = "SELECT CAST(ViewCount AS INT), CAST(DownloadCount AS INT) FROM dbo.Resources WHERE ResourceId = @ResourceId;";
                    var param = cmd.CreateParameter();
                    param.ParameterName = "@ResourceId";
                    param.Value = resourceId;
                    cmd.Parameters.Add(param);
                    await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                    if (await reader.ReadAsync(cancellationToken))
                    {
                        views = reader.IsDBNull(0) ? 0 : reader.GetInt32(0);
                        downloads = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                    }
                }
                finally
                {
                    if (shouldClose) await connection.CloseAsync();
                }
            }

            const string schemaCheckSql = "SELECT CASE WHEN OBJECT_ID(N'dbo.ResourceActivities', N'U') IS NULL THEN 0 ELSE 1 END AS [Value];";
            var activityTableExists = await _context.Database.SqlQueryRaw<int>(schemaCheckSql)
                .SingleAsync(cancellationToken) == 1;
            if (activityTableExists)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"INSERT INTO dbo.ResourceActivities (ResourceId, UserId, ActivityType) VALUES ({resourceId}, {userId}, N'View');",
                    cancellationToken);
            }

            return (views, downloads);
        }

        private async Task<int> RecordDownloadActivityAsync(int resourceId, int? userId, CancellationToken cancellationToken)
        {
            const string downloadColSql = "SELECT CASE WHEN COL_LENGTH(N'dbo.Resources', N'DownloadCount') IS NOT NULL THEN 1 ELSE 0 END AS [Value];";
            var hasDownloadCol = await _context.Database.SqlQueryRaw<int>(downloadColSql).SingleAsync(cancellationToken) == 1;

            var dbDownloads = 0;
            if (hasDownloadCol)
            {
                await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE dbo.Resources SET DownloadCount = DownloadCount + 1 WHERE ResourceId = {resourceId};",
                    cancellationToken);
                dbDownloads = await _context.Database
                    .SqlQueryRaw<int>("SELECT CAST(DownloadCount AS INT) AS [Value] FROM dbo.Resources WHERE ResourceId = {0};", resourceId)
                    .SingleOrDefaultAsync(cancellationToken);
            }

            const string schemaCheckSql = "SELECT CASE WHEN OBJECT_ID(N'dbo.ResourceActivities', N'U') IS NULL THEN 0 ELSE 1 END AS [Value];";
            var activityTableExists = await _context.Database.SqlQueryRaw<int>(schemaCheckSql)
                .SingleAsync(cancellationToken) == 1;

            if (!activityTableExists)
            {
                _logger.LogWarning("Resource download activity was not recorded because dbo.ResourceActivities is not installed.");
                return dbDownloads;
            }

            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO dbo.ResourceActivities (ResourceId, UserId, ActivityType) VALUES ({resourceId}, {userId}, N'Download');",
                cancellationToken);
            return dbDownloads;
        }

        private async Task DeleteDependentResourceRowsAsync(int resourceId, CancellationToken cancellationToken)
        {
            const string cleanupSql = @"
                IF OBJECT_ID(N'dbo.AdminAuditLogs', N'U') IS NOT NULL
                    UPDATE dbo.AdminAuditLogs SET TargetResourceId = NULL WHERE TargetResourceId = {0};
                IF OBJECT_ID(N'dbo.ResourceReports', N'U') IS NOT NULL
                    DELETE FROM dbo.ResourceReports WHERE ResourceId = {0};
                IF OBJECT_ID(N'dbo.ResourceActivities', N'U') IS NOT NULL
                    DELETE FROM dbo.ResourceActivities WHERE ResourceId = {0};
                IF OBJECT_ID(N'dbo.ResourceRatings', N'U') IS NOT NULL
                    DELETE FROM dbo.ResourceRatings WHERE ResourceId = {0};";
            await _context.Database.ExecuteSqlRawAsync(cleanupSql, new object[] { resourceId }, cancellationToken);
        }

        private (int? UserId, string? Role) GetCallerIdentity()
        {
            var idClaim = User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? User?.FindFirstValue("sub");
            int? parsedId = int.TryParse(idClaim, out var id) ? id : null;
            var role = User?.FindFirstValue(ClaimTypes.Role) ?? User?.FindFirstValue("role");
            return (parsedId, role);
        }

        private static string ExtractFieldFromDescription(string? description, string prefix)
        {
            if (string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(prefix))
            {
                return string.Empty;
            }

            foreach (var line in description.Split('\n', '\r'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed.Substring(prefix.Length).Trim();
                }
            }

            return string.Empty;
        }

        private static string BuildCombinedDescription(
            string? description,
            string? keywords,
            string? department,
            string? category)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(description))
            {
                parts.Add(description.Trim());
            }
            if (!string.IsNullOrWhiteSpace(department))
            {
                parts.Add($"Department: {department.Trim()}");
            }
            if (!string.IsNullOrWhiteSpace(category))
            {
                parts.Add($"Category: {category.Trim()}");
            }
            if (!string.IsNullOrWhiteSpace(keywords))
            {
                parts.Add($"Keywords: {keywords.Trim()}");
            }

            return string.Join(Environment.NewLine, parts);
        }

        private static bool IsValidDocumentContent(byte[] fileBytes, string extension, out string? error)
        {
            error = null;
            if (fileBytes == null || fileBytes.Length < 4)
            {
                error = "File content is too small to be a valid document.";
                return false;
            }

            var ext = extension.ToLowerInvariant();
            if (ext == ".pdf")
            {
                var header = Encoding.ASCII.GetString(fileBytes, 0, Math.Min(fileBytes.Length, 8));
                if (!header.StartsWith("%PDF-", StringComparison.Ordinal))
                {
                    error = "Invalid PDF file header.";
                    return false;
                }
                return true;
            }

            if (ext == ".docx" || ext == ".pptx")
            {
                // Office Open XML files are ZIP archives starting with PK (0x50, 0x4B)
                if (!(fileBytes[0] == 0x50 && fileBytes[1] == 0x4B))
                {
                    error = $"Invalid {ext} archive header.";
                    return false;
                }
                return true;
            }

            error = "Unsupported document extension.";
            return false;
        }

        private static string ComputeSha256Hex(byte[] bytes)
        {
            var hash = SHA256.HashData(bytes);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string BuildSafeDownloadFileName(string? title, string? fileType, string physicalPath)
        {
            var ext = Path.GetExtension(physicalPath);
            if (string.IsNullOrWhiteSpace(ext) && !string.IsNullOrWhiteSpace(fileType))
            {
                ext = "." + fileType.Trim().TrimStart('.').ToLowerInvariant();
            }
            if (string.IsNullOrWhiteSpace(ext))
            {
                ext = ".pdf";
            }

            var baseName = string.IsNullOrWhiteSpace(title) ? "resource" : title.Trim();
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(invalid, '_');
            }

            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = "resource";
            }

            return baseName.EndsWith(ext, StringComparison.OrdinalIgnoreCase)
                ? baseName
                : baseName + ext;
        }

        private static string ResolveContentType(string fileName, string? fileType)
        {
            var provider = new FileExtensionContentTypeProvider();
            if (provider.TryGetContentType(fileName, out var contentType) && !string.IsNullOrWhiteSpace(contentType))
            {
                return contentType;
            }

            return (fileType ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pdf" => "application/pdf",
                "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                _ => "application/octet-stream"
            };
        }

        private string GetStorageRootPath()
        {
            var configuredRoot = _configuration["Storage:RootPath"];
            var relativeOrRoot = string.IsNullOrWhiteSpace(configuredRoot) ? Path.Combine("Storage", "Resources") : configuredRoot;
            var fullRoot = Path.IsPathRooted(relativeOrRoot)
                ? Path.GetFullPath(relativeOrRoot)
                : Path.GetFullPath(Path.Combine(_environment.ContentRootPath, relativeOrRoot));
            return EnsureTrailingSeparator(fullRoot);
        }

        private string? ResolveWritePhysicalFilePath(string? relativeStorageKey)
        {
            if (string.IsNullOrWhiteSpace(relativeStorageKey) || Path.IsPathRooted(relativeStorageKey))
            {
                return null;
            }

            var normalized = relativeStorageKey.Replace('\\', '/').TrimStart('/');
            if (normalized.Contains("..", StringComparison.Ordinal))
            {
                return null;
            }

            var storageRoot = GetStorageRootPath();
            var fullPath = Path.GetFullPath(Path.Combine(storageRoot, normalized));
            return fullPath.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
        }

        private string? ResolveExistingPhysicalFilePath(string? storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey) || Path.IsPathRooted(storageKey))
            {
                return null;
            }

            var normalized = storageKey.Replace('\\', '/').TrimStart('/');
            if (normalized.Contains("..", StringComparison.Ordinal))
            {
                return null;
            }

            var storageRoot = GetStorageRootPath();
            var legacyUploadsRoot = EnsureTrailingSeparator(
                Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "uploads", "resources")));
            var contentRoot = EnsureTrailingSeparator(Path.GetFullPath(_environment.ContentRootPath));

            var candidatePaths = new List<string>();
            var primary = Path.GetFullPath(Path.Combine(storageRoot, normalized));
            if (primary.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase))
            {
                candidatePaths.Add(primary);
            }

            var legacyCandidate = Path.GetFullPath(Path.Combine(contentRoot, normalized));
            if (legacyCandidate.StartsWith(legacyUploadsRoot, StringComparison.OrdinalIgnoreCase) ||
                legacyCandidate.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase))
            {
                candidatePaths.Add(legacyCandidate);
            }

            foreach (var candidate in candidatePaths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (System.IO.File.Exists(candidate))
                {
                    return candidate;
                }
            }

            var fileName = Path.GetFileName(normalized);
            if (!string.IsNullOrWhiteSpace(fileName) && Directory.Exists(storageRoot))
            {
                var match = Directory.EnumerateFiles(storageRoot, fileName, SearchOption.AllDirectories)
                    .FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(match))
                {
                    var matchFull = Path.GetFullPath(match);
                    if (matchFull.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase))
                    {
                        return matchFull;
                    }
                }
            }

            return null;
        }

        private static string EnsureTrailingSeparator(string path) =>
            path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
                ? path
                : path + Path.DirectorySeparatorChar;

        private bool TryDeleteUploadedFile(string filePath)
        {
            if (!System.IO.File.Exists(filePath))
                return true;

            try
            {
                System.IO.File.Delete(filePath);
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogError(ex, "Failed to clean up a partially stored resource file.");
                return false;
            }
        }

    }
}


