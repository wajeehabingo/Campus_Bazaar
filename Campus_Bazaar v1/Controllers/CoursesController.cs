using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/courses")]
[AllowAnonymous]
public sealed class CoursesController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public CoursesController(ApplicationDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<CourseCatalogItemDto>>>> GetCourses(
        [FromQuery] string? departmentCode = null,
        [FromQuery] string? q = null,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Courses.AsNoTracking()
            .Include(course => course.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(departmentCode) &&
            !string.Equals(departmentCode, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedDepartment = departmentCode.Trim().ToUpperInvariant();
            query = query.Where(course => course.Department != null &&
                course.Department.DepartmentCode.ToUpper() == normalizedDepartment);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(course =>
                course.CourseCode.ToLower().Contains(term) ||
                course.CourseName.ToLower().Contains(term));
        }

        var courses = await query
            .OrderBy(course => course.Department!.DepartmentCode)
            .ThenBy(course => course.CourseCode)
            .Select(course => new CourseCatalogItemDto
            {
                CourseId = course.CourseId,
                CourseCode = course.CourseCode,
                CourseName = course.CourseName,
                DepartmentCode = course.Department!.DepartmentCode,
                DepartmentName = course.Department.DepartmentName
            })
            .ToListAsync(cancellationToken);

        return Ok(ApiResponse<List<CourseCatalogItemDto>>.SuccessResult(
            courses, "Course catalog retrieved successfully."));
    }
}
