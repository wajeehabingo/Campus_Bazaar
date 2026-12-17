using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Campus_Bazaar_v1.Data;
using Campus_Bazaar_v1.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Campus_Bazaar_v1.Controllers;

[ApiController]
[Route("api/resources/{resourceId:int}/ratings")]
public sealed class ResourceRatingsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ResourceRatingsController(ApplicationDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetRatings(int resourceId, CancellationToken cancellationToken)
    {
        var resourceExists = await _context.Resources.AsNoTracking()
            .AnyAsync(resource => resource.ResourceId == resourceId && resource.Status == "Published", cancellationToken);
        if (!resourceExists)
        {
            return NotFound(new { success = false, message = "Resource was not found." });
        }

        var ratings = await _context.ResourceRatings.AsNoTracking()
            .Where(rating => rating.ResourceId == resourceId)
            .OrderByDescending(rating => rating.CreatedAt)
            .Select(rating => new
            {
                studentName = rating.ReviewerName,
                rating.Rating,
                rating.Comment,
                rating.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Ok(new
        {
            averageRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(rating => rating.Rating), 1),
            totalRatings = ratings.Count,
            reviews = ratings.Select(rating => new
            {
                rating.studentName,
                rating.Rating,
                rating.Comment,
                createdAtLabel = rating.CreatedAt.ToString("yyyy-MM-dd")
            })
        });
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> SubmitRating(
        int resourceId,
        [FromBody] SubmitResourceRatingRequest request,
        CancellationToken cancellationToken)
    {
        var identity = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("userId")
            ?? User.FindFirstValue("sub");
        if (!int.TryParse(identity, out var userId) || userId <= 0)
        {
            return Unauthorized(new { success = false, message = "A valid student login is required to rate resources." });
        }

        if (request.Rating is < 1 or > 5)
        {
            return BadRequest(new { success = false, message = "Rating must be between 1 and 5." });
        }

        var comment = request.Comment?.Trim() ?? string.Empty;
        if (comment.Length is < 1 or > 1000)
        {
            return BadRequest(new { success = false, message = "Review comment must contain between 1 and 1000 characters." });
        }

        var resource = await _context.Resources.AsNoTracking()
            .FirstOrDefaultAsync(item => item.ResourceId == resourceId && item.Status == "Published", cancellationToken);
        if (resource is null)
        {
            return NotFound(new { success = false, message = "Resource was not found." });
        }

        var reviewer = await _context.Users.AsNoTracking()
            .Where(user => user.UserId == userId && user.AccountStatus == "Active")
            .Select(user => user.FullName)
            .SingleOrDefaultAsync(cancellationToken);
        if (reviewer is null)
        {
            return Unauthorized(new { success = false, message = "An active student account is required to rate resources." });
        }

        var existing = await _context.ResourceRatings
            .SingleOrDefaultAsync(rating => rating.ResourceId == resourceId && rating.UserId == userId, cancellationToken);
        if (existing is null)
        {
            existing = new ResourceRating
            {
                ResourceId = resourceId,
                UserId = userId,
                ReviewerName = reviewer,
                Rating = request.Rating,
                Comment = comment,
                CreatedAt = DateTime.UtcNow
            };
            _context.ResourceRatings.Add(existing);
        }
        else
        {
            existing.ReviewerName = reviewer;
            existing.Rating = request.Rating;
            existing.Comment = comment;
            existing.CreatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
        return Ok(new { success = true, message = "Your review has been saved." });
    }
}

public sealed class SubmitResourceRatingRequest
{
    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, StringLength(1000, MinimumLength = 1)]
    public string Comment { get; set; } = string.Empty;
}
