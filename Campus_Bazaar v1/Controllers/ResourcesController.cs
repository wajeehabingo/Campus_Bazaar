using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Campus_Bazaar_v1.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/resources")]
    public class ResourcesController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public ResourcesController(ApplicationDbContext context)
        {
            _context = context;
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
    }
}