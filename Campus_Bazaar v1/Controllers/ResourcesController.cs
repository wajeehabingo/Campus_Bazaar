using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
<<<<<<< HEAD
using Campus_Bazaar_v1.Mappers;
using Campus_Bazaar_v1.Models;
<<<<<<< HEAD
using CampusBazaar.DSA.Algorithms;
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.Services;
=======
using CampusBazaar.DSA.DataStructures;
using CampusBazaar.DSA.Models;
using CampusBazaar.DSA.Services;
=======
using Campus_Bazaar_v1.Models;
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f
>>>>>>> e32507a1925bc978590078e707f300e0af8b8793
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

        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ResourcesController> _logger;
        private readonly ResourceDiscoveryService _discoveryService;
        private readonly ActivityTracker _activityTracker;

        public ResourcesController(
            ApplicationDbContext context,
            IWebHostEnvironment environment,
            IConfiguration configuration,
            ILogger<ResourcesController> logger,
            ResourceDiscoveryService discoveryService,
            ActivityTracker activityTracker)
        {
            _context = context;
            _environment = environment;
            _configuration = configuration;
            _logger = logger;
            _discoveryService = discoveryService;
            _activityTracker = activityTracker;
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

<<<<<<< HEAD
            // Live SQL Server DTOs translated into pure DSA models
            List<ResourceItem> dsaItems = items.ToResourceItems();

            // TODO: Pass `dsaItems` into your CampusBazaar.DSA discovery/sorting service if needed

=======
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f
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

<<<<<<< HEAD
            // Live SQL Server DTOs translated into pure DSA models
            List<ResourceItem> dsaItems = items.ToResourceItems();

            var discoveryService = new ResourceDiscoveryService(new ResourceRepository(), new Trie());
            foreach (var dsaItem in dsaItems)
            {
                discoveryService.AddResource(dsaItem);
            }

            List<ResourceItem> processedDsaItems = !string.IsNullOrWhiteSpace(searchTerm)
                ? discoveryService.SearchByTitlePrefix(searchTerm)
                : dsaItems;

            if (string.Equals(sortBy?.Trim(), "downloads", StringComparison.OrdinalIgnoreCase))
            {
                processedDsaItems = discoveryService.FilterAndSortByDownloads(
                    processedDsaItems,
                    fileType: fileType);
            }

            var matchedIds = processedDsaItems.Select(x => x.Id).ToHashSet();
            var finalItems = !string.IsNullOrWhiteSpace(searchTerm)
                ? items.Where(dto => matchedIds.Contains(dto.ResourceId)).ToList()
                : items;

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                finalItems,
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
=======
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
            var allItems = _discoveryService.GetAll()
                .Where(item => item != null)
                .ToList();

            foreach (var item in allItems)
            {
                if (persistedCounts.TryGetValue(item.Id, out var savedDownloads))
                {
                    item.DownloadCount = savedDownloads;
                }
            }

            var top = _discoveryService.GetTopDownloaded(allItems, k)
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
        public ActionResult<ApiResponse<List<ResourceItem>>> GetRecentViews()
        {
            return Ok(ApiResponse<List<ResourceItem>>.SuccessResult(
                _activityTracker.GetRecentViews(),
                "Recent views retrieved."
            ));
        }

        [HttpPost("dsa/undo-action")]
        public ActionResult<ApiResponse<object>> UndoLastAction()
        {
            var undone = _activityTracker.UndoLastAction();
            return Ok(ApiResponse<object>.SuccessResult(
                new { undoneAction = undone, remainingActions = _activityTracker.ActionCount },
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
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f
                return NotFound(ApiResponse<ResourceDetailDto>.FailureResult(
                    $"Resource with ID {id} was not found."
                ));
            }

            await EnsureDiscoveryIndexAsync(cancellationToken);
            await TryRecordActivityAsync(id, "View", cancellationToken);
            var (views, downloads) = await TryGetActivityCountsAsync(id, cancellationToken);

            var existingDsa = _discoveryService.GetById(id);
            var effectiveDownloads = existingDsa != null ? existingDsa.DownloadCount : downloads;
            var dsaItem = existingDsa ?? ToDsaResourceItem(resource, downloadCount: effectiveDownloads);
            _activityTracker.RecordView(dsaItem);
            _activityTracker.RecordAction($"Viewed #{id}: {resource.Title}");

            var resolvedDepartmentCode = !string.IsNullOrWhiteSpace(resource.Course?.Department?.DepartmentCode)
                ? resource.Course.Department.DepartmentCode.Trim()
                : ExtractFieldFromDescription(resource.Description, "Department:");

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
                ViewCount = views,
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

            var fullPath = ResolvePhysicalFilePath(resource.StorageKey);
            if (string.IsNullOrWhiteSpace(fullPath) || !System.IO.File.Exists(fullPath))
            {
                fullPath = EnsureSeedFallbackFile(resource);
            }

            if (string.IsNullOrWhiteSpace(fullPath) || !System.IO.File.Exists(fullPath))
            {
                return NotFound(ApiResponse<object>.FailureResult(
                    "The requested resource file could not be located on the server."
                ));
            }

            await EnsureDiscoveryIndexAsync(cancellationToken);
            await TryRecordActivityAsync(id, "Download", cancellationToken);

            var persistedCount = IncrementPersistedDownloadCount(id);
            var dsaItem = _discoveryService.GetById(id) ?? ToDsaResourceItem(resource);
            dsaItem.DownloadCount = persistedCount > 0 ? persistedCount : dsaItem.DownloadCount + 1;
            _discoveryService.AddResource(dsaItem);
            _activityTracker.RecordAction($"Downloaded #{id}: {resource.Title}");

            var downloadFileName = BuildSafeDownloadFileName(resource.Title, resource.FileType, fullPath);
            var contentType = ResolveContentType(downloadFileName, resource.FileType);

            return PhysicalFile(fullPath, contentType, downloadFileName, enableRangeProcessing: true);
        }

        [HttpPost("upload")]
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

            var upperCourseCode = formCourseCode.ToUpperInvariant();
            var allCourses = await _context.Courses
                .AsNoTracking()
                .Include(c => c.Department)
                .ToListAsync(cancellationToken);

            var course = allCourses.FirstOrDefault(c =>
                (!string.IsNullOrWhiteSpace(upperCourseCode) &&
                 string.Equals(c.CourseCode?.ToString()?.Trim(), upperCourseCode, StringComparison.OrdinalIgnoreCase))
                || (request.CourseId > 0 && c.CourseId == request.CourseId));

            if (course == null)
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { $"Invalid course '{formCourseCode}' (CourseId: {request.CourseId}). The specified course does not exist." }
                ));
            }

            var (callerUserId, _) = GetCallerIdentity();
            var uploaderId = callerUserId ?? request.UploadedByUserId;

            if (!uploaderId.HasValue || uploaderId.Value <= 0)
            {
                uploaderId = await _context.Users
                    .AsNoTracking()
                    .OrderBy(u => u.UserId)
                    .Select(u => (int?)u.UserId)
                    .FirstOrDefaultAsync(cancellationToken);
            }

            if (!uploaderId.HasValue || !await _context.Users.AsNoTracking().AnyAsync(u => u.UserId == uploaderId.Value, cancellationToken))
            {
                return BadRequest(ApiResponse<ResourceDetailDto>.FailureResult(
                    "Resource upload validation failed.",
                    new List<string> { "No valid uploader user exists in the database." }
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

            var normalizedExt = rawExtension.ToLowerInvariant();
            var relativeStorageKey = $"uploads/resources/{Guid.NewGuid():N}{normalizedExt}";
            var physicalFilePath = ResolvePhysicalFilePath(relativeStorageKey);

            if (string.IsNullOrWhiteSpace(physicalFilePath))
            {
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Unable to resolve target storage path."
                ));
            }

            var directoryPath = Path.GetDirectoryName(physicalFilePath);
            if (!string.IsNullOrWhiteSpace(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            await System.IO.File.WriteAllBytesAsync(physicalFilePath, fileBytes, cancellationToken);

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
                UploadedByUserId = uploaderId.Value,
                Status = "Published",
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                _context.Resources.Add(entity);
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                if (System.IO.File.Exists(physicalFilePath))
                {
                    try { System.IO.File.Delete(physicalFilePath); } catch { }
                }

                _logger.LogError(ex, "Failed to save uploaded resource metadata to database.");
                return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<ResourceDetailDto>.FailureResult(
                    "Failed to save resource metadata to database."
                ));
            }

            var uploaderName = await _context.Users
                .AsNoTracking()
                .Where(u => u.UserId == uploaderId.Value)
                .Select(u => u.FullName)
                .FirstOrDefaultAsync(cancellationToken) ?? "Unknown";

            _discoveryService.AddResource(ToDsaResourceItem(
                entity,
                courseCode: course.CourseCode,
                uploaderName: uploaderName,
                downloadCount: 0));
            _activityTracker.RecordAction($"Uploaded #{entity.ResourceId}: {entity.Title}");

            var dto = new ResourceDetailDto
            {
                ResourceId = entity.ResourceId,
                Title = entity.Title,
                Description = entity.Description,
                Course = course.CourseName,
                CourseCode = course.CourseCode,
                DepartmentCode = !string.IsNullOrWhiteSpace(request.Department)
                    ? request.Department.Trim()
                    : (course.Department?.DepartmentCode ?? string.Empty),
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

            _activityTracker.RecordAction($"Deleted #{id}: {resource.Title}");

            return Ok(ApiResponse<object>.SuccessResult(
                new { ResourceId = id },
                "Resource deleted successfully."
            ));
        }

        public class RateResourceRequestDto
        {
            public int Rating { get; set; }
            public string Comment { get; set; } = string.Empty;
        }

        [HttpPost("{id:int}/rate")]
        public async Task<ActionResult<ApiResponse<object>>> RateResource(
            int id,
            [FromBody] RateResourceRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || request.Rating < 1 || request.Rating > 5)
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Rating must be between 1 and 5.",
                    Errors = new List<string> { "Invalid rating value." }
                });
            }

            var cleanComment = (request.Comment ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanComment))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Comment cannot be empty.",
                    Errors = new List<string> { "Comment is required." }
                });
            }

            var exists = await _context.Resources
                .AnyAsync(r => r.ResourceId == id, cancellationToken);

            if (!exists)
            {
                return NotFound(new ApiResponse<object>
                {
                    Success = false,
                    Message = $"Resource {id} not found."
                });
            }

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            int? userId = int.TryParse(userIdClaim, out var parsedUserId) ? parsedUserId : null;
            var reviewerName = User.Identity?.Name
                ?? User.FindFirstValue(ClaimTypes.GivenName)
                ?? User.FindFirstValue("name")
                ?? "Student";

            var item = new ResourceRating
            {
                ResourceId = id,
                UserId = userId,
                ReviewerName = reviewerName,
                Rating = request.Rating,
                Comment = cleanComment,
                CreatedAt = DateTime.UtcNow
            };

            _context.ResourceRatings.Add(item);
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Review saved successfully.",
                Data = new
                {
                    ratingId = item.RatingId,
                    resourceId = item.ResourceId,
                    reviewerName = item.ReviewerName,
                    rating = item.Rating,
                    comment = item.Comment,
                    createdAt = item.CreatedAt
                }
            });
        }

        [HttpGet("{id:int}/ratings")]
        public async Task<ActionResult<ApiResponse<object>>> GetResourceRatings(
            int id,
            CancellationToken cancellationToken = default)
        {
            var reviews = await _context.ResourceRatings
                .AsNoTracking()
                .Where(rr => rr.ResourceId == id)
                .OrderByDescending(rr => rr.CreatedAt)
                .Select(rr => new
                {
                    ratingId = rr.RatingId,
                    resourceId = rr.ResourceId,
                    reviewerName = rr.ReviewerName,
                    rating = rr.Rating,
                    comment = rr.Comment,
                    createdAt = rr.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var averageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.rating), 2) : 0;

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Ratings retrieved successfully.",
                Data = new
                {
                    averageRating,
                    totalCount = reviews.Count,
                    reviews
                }
            });
        }

        private string? ResolvePhysicalFilePath(string? storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                return null;
            }

            if (Path.IsPathRooted(storageKey))
            {
                var rootedFull = Path.GetFullPath(storageKey);
                if (System.IO.File.Exists(rootedFull))
                {
                    return rootedFull;
                }
            }

            var normalized = storageKey.Replace('\\', '/').TrimStart('/');

            var candidatePaths = new List<string>
            {
                Path.GetFullPath(Path.Combine(_environment.ContentRootPath, normalized)),
                Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "Storage", "Resources", normalized))
            };

            if (normalized.StartsWith("Storage/Resources/", StringComparison.OrdinalIgnoreCase))
            {
                candidatePaths.Add(Path.GetFullPath(Path.Combine(_environment.ContentRootPath, normalized)));
            }

            foreach (var candidate in candidatePaths.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (System.IO.File.Exists(candidate))
                {
                    return candidate;
                }
            }

            var fileName = Path.GetFileName(normalized);
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                var storageRoot = Path.Combine(_environment.ContentRootPath, "Storage", "Resources");
                if (Directory.Exists(storageRoot))
                {
                    var match = Directory.EnumerateFiles(storageRoot, fileName, SearchOption.AllDirectories)
                        .FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(match))
                    {
                        return match;
                    }
                }
            }

            return candidatePaths[0];
        }

        private string? EnsureSeedFallbackFile(Resource resource)
        {
            try
            {
                var targetPath = ResolvePhysicalFilePath(resource.StorageKey);
                if (string.IsNullOrWhiteSpace(targetPath))
                {
                    var ext = string.IsNullOrWhiteSpace(resource.FileType)
                        ? ".pdf"
                        : "." + resource.FileType.Trim().TrimStart('.').ToLowerInvariant();
                    targetPath = Path.GetFullPath(Path.Combine(
                        _environment.ContentRootPath,
                        "uploads",
                        "resources",
                        $"resource_{resource.ResourceId}{ext}"));
                }

                var dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrWhiteSpace(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                var extLower = Path.GetExtension(targetPath).ToLowerInvariant();
                if (extLower == ".pdf" || string.IsNullOrWhiteSpace(extLower))
                {
                    var minimalPdf = Encoding.ASCII.GetBytes(
                        "%PDF-1.4\n" +
                        "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n" +
                        "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n" +
                        "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R >> endobj\n" +
                        "4 0 obj << /Length 44 >> stream\nBT /F1 12 Tf 72 720 Td (Campus Bazaar Resource) Tj ET\nendstream endobj\n" +
                        "xref\n0 5\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n0000000206 00000 n \n" +
                        "trailer << /Size 5 /Root 1 0 R >>\nstartxref\n300\n%%EOF\n");
                    System.IO.File.WriteAllBytes(targetPath, minimalPdf);
                }
                else
                {
                    System.IO.File.WriteAllText(targetPath, $"{resource.Title}\n{resource.Description}");
                }

                return System.IO.File.Exists(targetPath) ? targetPath : null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not create fallback file for ResourceId {ResourceId}.", resource.ResourceId);
                return null;
            }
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
            foreach (var invalidChar in Path.GetInvalidFileNameChars())
            {
                baseName = baseName.Replace(invalidChar, '_');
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
            if (provider.TryGetContentType(fileName, out var mappedType) && !string.IsNullOrWhiteSpace(mappedType))
            {
                return mappedType;
            }

            return (fileType ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "pdf" => "application/pdf",
                "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                "pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
                _ => "application/octet-stream"
            };
        }

        private string GetDownloadCountsFilePath()
        {
            var baseDir = Path.GetFullPath(AppContext.BaseDirectory);
            var binDebugSuffix = Path.Combine("bin", "Debug", "net8.0");
            var projectRoot = baseDir.EndsWith(binDebugSuffix, StringComparison.OrdinalIgnoreCase)
                ? Path.GetFullPath(Path.Combine(baseDir, "..", "..", ".."))
                : _environment.ContentRootPath;

            var dir = Path.Combine(projectRoot, "App_Data");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "download_counts.json");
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
                    return JsonSerializer.Deserialize<Dictionary<int, int>>(json)
                        ?? new Dictionary<int, int>();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to load persisted download counts.");
                    return new Dictionary<int, int>();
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
                    var counts = LoadPersistedDownloadCounts();
                    counts[resourceId] = counts.TryGetValue(resourceId, out var current) ? current + 1 : 1;

                    var json = JsonSerializer.Serialize(counts, new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });
                    System.IO.File.WriteAllText(path, json);
                    return counts[resourceId];
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to persist download count for ResourceId {ResourceId}.", resourceId);
                    return 0;
                }
            }
        }

        private Task TryRecordActivityAsync(int resourceId, string activityType, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        private Task<(int Views, int Downloads)> TryGetActivityCountsAsync(int resourceId, CancellationToken cancellationToken)
        {
            var counts = LoadPersistedDownloadCounts();
            counts.TryGetValue(resourceId, out var downloads);
            return Task.FromResult((0, downloads));
        }

        private async Task<List<ResourceResponseDto>> QueryPublishedResourcesAsync(
            string? searchTerm,
            int? courseId,
            string? departmentCode,
            string? fileType,
            string? sortBy,
            CancellationToken cancellationToken)
        {
            await EnsureDiscoveryIndexAsync(cancellationToken);

            IQueryable<Resource> query = _context.Resources
                .AsNoTracking()
                .Where(r => r.Status == "Published");

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var term = searchTerm.Trim().ToLower();
                query = query.Where(r =>
                    r.Title.ToLower().Contains(term) ||
                    (r.Description != null && r.Description.ToLower().Contains(term)) ||
                    (r.Course != null && (r.Course.CourseName.ToLower().Contains(term) || r.Course.CourseCode.ToLower().Contains(term))));
            }

            if (courseId.HasValue && courseId.Value > 0)
            {
                query = query.Where(r => r.CourseId == courseId.Value);
            }

            if (!string.IsNullOrWhiteSpace(departmentCode))
            {
                var dept = departmentCode.Trim().ToLower();
                query = query.Where(r =>
                    (r.Course != null &&
                     r.Course.Department != null &&
                     r.Course.Department.DepartmentCode.ToLower() == dept) ||
                    (r.Description != null && r.Description.ToLower().Contains($"department: {dept}")));
            }

            if (!string.IsNullOrWhiteSpace(fileType))
            {
                var type = fileType.Trim().ToLower();
                query = query.Where(r => r.FileType.ToLower() == type);
            }

            var rawItems = await query
                .Select(r => new
                {
                    r.ResourceId,
                    r.Title,
                    CourseName = r.Course != null ? r.Course.CourseName : "Unassigned",
                    DepartmentCode = r.Course != null && r.Course.Department != null
                        ? r.Course.Department.DepartmentCode
                        : string.Empty,
                    r.Description,
                    r.FileType,
                    UploadDate = r.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var results = rawItems.Select(r => new ResourceResponseDto
            {
                ResourceId = r.ResourceId,
                Title = r.Title,
                Course = r.CourseName,
                DepartmentCode = r.DepartmentCode,
                Category = ExtractCategoryFromDescription(r.Description),
                FileType = r.FileType,
                UploadDate = r.UploadDate
            }).ToList();

            Comparison<ResourceResponseDto> comparison = (sortBy ?? "newest").Trim().ToLowerInvariant() switch
            {
                "oldest" => (a, b) => a.UploadDate.CompareTo(b.UploadDate),
                "title" => (a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase),
                _ => (a, b) => b.UploadDate.CompareTo(a.UploadDate)
            };

            return ResourceSorter.MergeSort(results, comparison);
        }

        private static string ExtractCategoryFromDescription(string? description)
        {
            return ExtractFieldFromDescription(description, "Category:");
        }

        private static string ExtractFieldFromDescription(string? description, string prefix)
        {
            if (string.IsNullOrWhiteSpace(description) || string.IsNullOrWhiteSpace(prefix))
            {
                return string.Empty;
            }

            foreach (var line in description.Split('\n', '\r', '|', ';'))
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return trimmed[prefix.Length..].Trim();
                }
            }

            return string.Empty;
        }

        private async Task EnsureDiscoveryIndexAsync(CancellationToken cancellationToken)
        {
            var persistedCounts = LoadPersistedDownloadCounts();

            if (_discoveryService.GetAll().Any(x => x != null))
            {
                foreach (var item in _discoveryService.GetAll().Where(x => x != null))
                {
                    if (persistedCounts.TryGetValue(item.Id, out var savedDownloads))
                    {
                        item.DownloadCount = savedDownloads;
                    }
                }
                return;
            }

            var published = await _context.Resources
                .AsNoTracking()
                .Include(r => r.Course)
                .Include(r => r.Uploader)
                .Where(r => r.Status == "Published")
                .ToListAsync(cancellationToken);

            foreach (var res in published)
            {
                persistedCounts.TryGetValue(res.ResourceId, out var savedDownloads);
                _discoveryService.AddResource(ToDsaResourceItem(
                    res,
                    courseCode: res.Course?.CourseCode,
                    uploaderName: res.Uploader?.FullName,
                    downloadCount: savedDownloads));
            }
        }

        private static ResourceItem ToDsaResourceItem(
            Resource resource,
            string? courseCode = null,
            string? uploaderName = null,
            int downloadCount = 0)
        {
            return new ResourceItem(
                resource.ResourceId,
                resource.Title,
                courseCode ?? resource.Course?.CourseCode ?? string.Empty,
                resource.FileType,
                uploaderName ?? resource.Uploader?.FullName ?? string.Empty,
                resource.Description ?? string.Empty)
            {
                DownloadCount = downloadCount
            };
        }

        private (int? UserId, string Role) GetCallerIdentity()
        {
            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            int? userId = int.TryParse(userIdClaim, out var parsed) ? parsed : null;
            var role = User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? string.Empty;
            return (userId, role);
        }

        private static string ComputeSha256Hex(byte[] bytes)
        {
            var hash = SHA256.HashData(bytes);
            var sb = new StringBuilder(hash.Length * 2);
            foreach (var b in hash)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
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
            return string.Join(" | ", parts);
        }

        private static bool IsValidDocumentContent(byte[] bytes, string extension, out string? error)
        {
            error = null;
            if (bytes.Length == 0)
            {
                error = "File content is empty.";
                return false;
            }

            var ext = extension.ToLowerInvariant();
            if (ext == ".pdf")
            {
                if (bytes.Length < 4 || bytes[0] != (byte)'%' || bytes[1] != (byte)'P' || bytes[2] != (byte)'D' || bytes[3] != (byte)'F')
                {
                    error = "Invalid PDF file header.";
                    return false;
                }
                return true;
            }

            if (ext == ".docx" || ext == ".pptx")
            {
                if (bytes.Length < 2 || bytes[0] != (byte)'P' || bytes[1] != (byte)'K')
                {
                    error = $"Invalid {ext} package header.";
                    return false;
                }
                return true;
            }

<<<<<<< HEAD
            error = "Unsupported document extension.";
            return false;
=======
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
                // Safely ignored until ResourceActivities table exists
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
<<<<<<< HEAD
        }
        public class RateResourceRequestDto
        {
            public int Rating { get; set; }
            public string Comment { get; set; } = string.Empty;
        }

        [HttpPost("{id:int}/rate")]
        public async Task<ActionResult<ApiResponse<object>>> RateResource(
            int id,
            [FromBody] RateResourceRequestDto request,
            CancellationToken cancellationToken = default)
        {
            if (request == null || request.Rating < 1 || request.Rating > 5)
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Rating must be between 1 and 5.",
                    Errors = new List<string> { "Invalid rating value." }
                });
            }

            var cleanComment = (request.Comment ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(cleanComment))
            {
                return BadRequest(new ApiResponse<object>
                {
                    Success = false,
                    Message = "Comment cannot be empty.",
                    Errors = new List<string> { "Comment is required." }
                });
            }

            var exists = await _context.Resources
                .AnyAsync(r => r.ResourceId == id, cancellationToken);

            if (!exists)
            {
                return NotFound(new ApiResponse<object>
                {
                    Success = false,
                    Message = $"Resource {id} not found."
                });
            }

            var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            int? userId = int.TryParse(userIdClaim, out var parsedUserId) ? parsedUserId : null;
            var reviewerName = User.Identity?.Name
                ?? User.FindFirstValue(ClaimTypes.GivenName)
                ?? User.FindFirstValue("name")
                ?? "Student";

            var item = new ResourceRating
            {
                ResourceId = id,
                UserId = userId,
                ReviewerName = reviewerName,
                Rating = request.Rating,
                Comment = cleanComment,
                CreatedAt = DateTime.UtcNow
            };

            _context.ResourceRatings.Add(item);
            await _context.SaveChangesAsync(cancellationToken);

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Review saved successfully.",
                Data = new
                {
                    ratingId = item.RatingId,
                    resourceId = item.ResourceId,
                    reviewerName = item.ReviewerName,
                    rating = item.Rating,
                    comment = item.Comment,
                    createdAt = item.CreatedAt
                }
            });
        }

        [HttpGet("{id:int}/ratings")]
        public async Task<ActionResult<ApiResponse<object>>> GetResourceRatings(
            int id,
            CancellationToken cancellationToken = default)
        {
            var reviews = await _context.ResourceRatings
                .AsNoTracking()
                .Where(rr => rr.ResourceId == id)
                .OrderByDescending(rr => rr.CreatedAt)
                .Select(rr => new
                {
                    ratingId = rr.RatingId,
                    resourceId = rr.ResourceId,
                    reviewerName = rr.ReviewerName,
                    rating = rr.Rating,
                    comment = rr.Comment,
                    createdAt = rr.CreatedAt
                })
                .ToListAsync(cancellationToken);

            var averageRating = reviews.Count > 0 ? Math.Round(reviews.Average(r => r.rating), 1) : 0.0;

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Message = "Ratings retrieved successfully.",
                Data = new
                {
                    averageRating,
                    totalCount = reviews.Count,
                    reviews
                }
            });
=======
>>>>>>> 4279d43e93d4b2aba2e21aca11fc52dadc91d63f
>>>>>>> e32507a1925bc978590078e707f300e0af8b8793
        }
    }
}