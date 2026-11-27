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
        public async Task<ActionResult<ApiResponse<List<ResourceResponseDto>>>> GetResources(CancellationToken cancellationToken)
        {
            List<ResourceResponseDto> resources = await _context.Resources
                .AsNoTracking()
                .Where(r => r.PublicationStatus == "Published")
                .OrderByDescending(r => r.UploadDate)
                .Select(r => new ResourceResponseDto
                {
                    ResourceId = r.ResourceId,
                    Title = r.Title,
                    Course = r.Course != null ? r.Course.CourseName : string.Empty,
                    FileType = r.FileType,
                    UploadDate = r.UploadDate
                })
                .ToListAsync(cancellationToken);

            return Ok(ApiResponse<List<ResourceResponseDto>>.SuccessResult(
                resources,
                "Published resources retrieved successfully."
            ));
        }
    }
}