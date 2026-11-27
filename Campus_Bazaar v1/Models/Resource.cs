using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Campus_Bazaar_v1.Models
{
    [Table("Resources")]
    public class Resource
    {
        [Key]
        [Column("ResourceId")]
        public int ResourceId { get; set; }

        [Required]
        [MaxLength(200)]
        [Column("Title")]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        [Column("Description")]
        public string? Description { get; set; }

        [Required]
        [MaxLength(500)]
        [Column("FilePath")]
        public string FilePath { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        [Column("FileType")]
        public string FileType { get; set; } = string.Empty;

        [Column("CourseId")]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public Course? Course { get; set; }

        [Column("UploaderId")]
        public int UploaderId { get; set; }

        [ForeignKey(nameof(UploaderId))]
        public User? Uploader { get; set; }

        [Required]
        [MaxLength(30)]
        [Column("PublicationStatus")]
        public string PublicationStatus { get; set; } = "Published";

        [Column("UploadDate")]
        public DateTime UploadDate { get; set; } = DateTime.UtcNow;
    }
}