using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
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
            [FromQuery] int? courseId = null,
            [FromQuery] string? departmentCode = null,
            [FromQuery] string? fileType = null,
            [FromQuery] string? sortBy = "newest",
            CancellationToken cancellationToken = default)
        {
            var query = _context.Resources
                .AsNoTracking()
                .Where(r => r.Status == "Published");

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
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
                query = query.Where(r => r.Course != null &&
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

            var resources = await query
                .Select(r => new ResourceResponseDto
                {
                    ResourceId = r.ResourceId,
                    Title = r.Title,
                    Course = r.Course != null ? r.Course.CourseName : "Unassigned",
                    FileType = r.FileType,
                    UploadDate = r.CreatedAt
                })
                .ToListAsync(cancellationToken);

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                resources,
                "Resources retrieved successfully from database."
            ));
        }
    }
}