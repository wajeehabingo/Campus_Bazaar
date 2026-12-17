using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Campus_Bazaar_v1.DTOs
{
    public class UploadResourceDto
    {
        [Required]
        public IFormFile File { get; set; } = default!;

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        [Range(0, int.MaxValue, ErrorMessage = "CourseId cannot be negative.")]
        public int CourseId { get; set; }

        [MaxLength(200)]
        public string? Keywords { get; set; }

        [MaxLength(50)]
        public string? Department { get; set; }

        [MaxLength(50)]
        public string? Category { get; set; }

        public int? UploadedByUserId { get; set; }
    }
}