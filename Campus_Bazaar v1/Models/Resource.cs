using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Campus_Bazaar_v1.Models
{
    public class Resource
    {
        [Key]
        public int ResourceId { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        [MaxLength(500)]
        public string StorageKey { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string FileType { get; set; } = string.Empty;

        public long FileSize { get; set; }

        [MaxLength(64)]
        public string? FileHash { get; set; }

        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public Course? Course { get; set; }

        public int UploadedByUserId { get; set; }

        [ForeignKey(nameof(UploadedByUserId))]
        public User? Uploader { get; set; }

        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "Published";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}