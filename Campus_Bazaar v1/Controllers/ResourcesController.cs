using Microsoft.AspNetCore.Mvc;

namespace Campus_Bazaar_v1.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ResourcesController : ControllerBase
    {
        [HttpGet]
        public IActionResult GetResources()
        {
            return Ok(new
            {
                success = true,
                message = "Resources endpoint is working.",
                data = new List<object>()
            });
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
        }
    }
}